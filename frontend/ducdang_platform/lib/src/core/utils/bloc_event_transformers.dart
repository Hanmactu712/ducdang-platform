import 'dart:async';

import 'package:flutter_bloc/flutter_bloc.dart';

/// Pure-Dart [EventTransformer] helpers without extra external dependencies.
///
abstract final class BlocEventTransformers {
  /// Debounces incoming events by [duration] before forwarding the latest event.
  static EventTransformer<E> debounce<E>(Duration duration) {
    return (events, mapper) {
      final controller = StreamController<E>.broadcast();
      Timer? timer;
      StreamSubscription<E>? inputSub;
      final activeInnerSubs = <StreamSubscription<E>>{};
      var inputDone = false;

      controller
        ..onListen = () {
          inputSub = events.listen(
            (event) {
              timer?.cancel();
              timer = Timer(duration, () {
                if (controller.isClosed) return;
                final innerSub = mapper(event).listen(
                  controller.add,
                  onError: controller.addError,
                );
                activeInnerSubs.add(innerSub);
                innerSub.onDone(() {
                  activeInnerSubs.remove(innerSub);
                  if (inputDone &&
                      activeInnerSubs.isEmpty &&
                      !controller.isClosed) {
                    unawaited(controller.close());
                  }
                });
              });
            },
            onError: controller.addError,
            onDone: () {
              inputDone = true;
              if ((timer == null || !timer!.isActive) &&
                  activeInnerSubs.isEmpty &&
                  !controller.isClosed) {
                unawaited(controller.close());
              }
            },
          );
        }
        ..onCancel = () async {
          timer?.cancel();
          await inputSub?.cancel();
          for (final sub in activeInnerSubs.toList()) {
            await sub.cancel();
          }
          activeInnerSubs.clear();
        };

      return controller.stream;
    };
  }

  /// Cancels any active mapped stream when a new event arrives (`switchMap`).
  static EventTransformer<E> restartable<E>() {
    return (events, mapper) {
      final controller = StreamController<E>.broadcast();
      StreamSubscription<E>? inputSub;
      StreamSubscription<E>? activeInner;
      var inputDone = false;

      void tryClose() {
        if (inputDone && activeInner == null && !controller.isClosed) {
          unawaited(controller.close());
        }
      }

      controller
        ..onListen = () {
          inputSub = events.listen(
            (event) {
              unawaited(activeInner?.cancel());
              activeInner = null;
              late final StreamSubscription<E> sub;
              sub = mapper(event).listen(
                controller.add,
                onError: controller.addError,
                onDone: () {
                  if (identical(activeInner, sub)) {
                    activeInner = null;
                  }
                  tryClose();
                },
              );
              activeInner = sub;
            },
            onError: controller.addError,
            onDone: () {
              inputDone = true;
              tryClose();
            },
          );
        }
        ..onCancel = () async {
          await activeInner?.cancel();
          activeInner = null;
          await inputSub?.cancel();
        };

      return controller.stream;
    };
  }

  /// Composes [debounce] with [restartable] for search query events.
  static EventTransformer<E> debounceRestartable<E>(Duration duration) {
    return (events, mapper) {
      final debounced = _debounceStream(events, duration);
      return restartable<E>()(debounced, mapper);
    };
  }

  /// Drops incoming events while a previous mapped stream is still active.
  static EventTransformer<E> droppable<E>() {
    return (events, mapper) {
      final controller = StreamController<E>.broadcast();
      StreamSubscription<E>? inputSub;
      StreamSubscription<E>? activeInner;
      var inputDone = false;

      void tryClose() {
        if (inputDone && activeInner == null && !controller.isClosed) {
          unawaited(controller.close());
        }
      }

      controller
        ..onListen = () {
          inputSub = events.listen(
            (event) {
              if (activeInner != null) return;
              late final StreamSubscription<E> sub;
              sub = mapper(event).listen(
                controller.add,
                onError: controller.addError,
                onDone: () {
                  if (identical(activeInner, sub)) {
                    activeInner = null;
                  }
                  tryClose();
                },
              );
              activeInner = sub;
            },
            onError: controller.addError,
            onDone: () {
              inputDone = true;
              tryClose();
            },
          );
        }
        ..onCancel = () async {
          await activeInner?.cancel();
          activeInner = null;
          await inputSub?.cancel();
        };

      return controller.stream;
    };
  }

  /// Throttles incoming events over [duration] windows.
  static EventTransformer<E> throttle<E>(
    Duration duration, {
    bool leading = true,
    bool trailing = false,
  }) {
    return (events, mapper) {
      final controller = StreamController<E>.broadcast();
      Timer? timer;
      StreamSubscription<E>? inputSub;
      final activeInnerSubs = <StreamSubscription<E>>{};
      var inputDone = false;
      var inWindow = false;
      var hasTrailing = false;
      E? trailingEvent;

      void tryClose() {
        if (inputDone &&
            !inWindow &&
            activeInnerSubs.isEmpty &&
            !controller.isClosed) {
          unawaited(controller.close());
        }
      }

      void dispatch(E event) {
        if (controller.isClosed) return;
        late final StreamSubscription<E> innerSub;
        innerSub = mapper(event).listen(
          controller.add,
          onError: controller.addError,
          onDone: () {
            activeInnerSubs.remove(innerSub);
            tryClose();
          },
        );
        activeInnerSubs.add(innerSub);
      }

      late void Function() startWindow;
      startWindow = () {
        inWindow = true;
        timer?.cancel();
        timer = Timer(duration, () {
          if (trailing && hasTrailing && !controller.isClosed) {
            final next = trailingEvent as E;
            trailingEvent = null;
            hasTrailing = false;
            dispatch(next);
            startWindow();
            return;
          }
          inWindow = false;
          tryClose();
        });
      };

      controller
        ..onListen = () {
          inputSub = events.listen(
            (event) {
              if (!inWindow) {
                startWindow();
                if (leading) {
                  dispatch(event);
                } else if (trailing) {
                  trailingEvent = event;
                  hasTrailing = true;
                }
              } else if (trailing) {
                trailingEvent = event;
                hasTrailing = true;
              }
            },
            onError: controller.addError,
            onDone: () {
              inputDone = true;
              tryClose();
            },
          );
        }
        ..onCancel = () async {
          timer?.cancel();
          timer = null;
          inWindow = false;
          hasTrailing = false;
          trailingEvent = null;
          await inputSub?.cancel();
          for (final sub in activeInnerSubs.toList()) {
            await sub.cancel();
          }
          activeInnerSubs.clear();
        };

      return controller.stream;
    };
  }

  static Stream<E> _debounceStream<E>(Stream<E> events, Duration duration) {
    final controller = StreamController<E>.broadcast();
    Timer? timer;
    StreamSubscription<E>? sub;
    var inputDone = false;

    controller
      ..onListen = () {
        sub = events.listen(
          (event) {
            timer?.cancel();
            timer = Timer(duration, () {
              if (!controller.isClosed) {
                controller.add(event);
              }
              if (inputDone && !controller.isClosed) {
                unawaited(controller.close());
              }
            });
          },
          onError: controller.addError,
          onDone: () {
            inputDone = true;
            if ((timer == null || !timer!.isActive) && !controller.isClosed) {
              unawaited(controller.close());
            }
          },
        );
      }
      ..onCancel = () async {
        timer?.cancel();
        await sub?.cancel();
      };

    return controller.stream;
  }
}
