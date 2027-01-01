import 'dart:async';

import 'package:ducdang_platform/core.dart';
import 'package:flutter_test/flutter_test.dart';

class _TestCubit extends SafeCubit<int> {
  _TestCubit() : super(0);

  void increment() => safeEmit(state + 1);
  void emitViaOverride(int value) => emit(value);

  Future<void> runAsync(
    Future<void> Function(CancellableOperationToken token) fn,
  ) => runGuarded(fn);
}

sealed class _TestEvent {}

class _IncEvent extends _TestEvent {
  _IncEvent(this.value);
  final int value;
}

class _TestBloc extends SafeBloc<_TestEvent, int> {
  _TestBloc({EventTransformer<_IncEvent>? transformer}) : super(0) {
    onSafe<_IncEvent>(
      (event, emit) async {
        safeEmit(emit, event.value);
      },
      transformer: transformer,
    );
  }
}

void main() {
  group('SafeCubit', () {
    test('safeEmit updates while open and drops emits after close', () async {
      final cubit = _TestCubit()
        ..increment()
        ..emitViaOverride(2);
      expect(cubit.state, 2);

      await cubit.close();
      cubit
        ..increment()
        ..emitViaOverride(3);
      expect(cubit.state, 2);
    });

    test('runGuarded cancels operation token on close', () async {
      final cubit = _TestCubit();
      final completer = Completer<void>();
      late CancellableOperationToken captured;

      final future = cubit.runAsync((token) async {
        captured = token;
        await completer.future;
      });
      expect(captured.isCancelled, isFalse);

      await cubit.close();
      expect(captured.isCancelled, isTrue);
      completer.complete();
      await future;
    });
  });

  group('SafeBloc & BlocEventTransformers', () {
    test('SafeBloc emits while open and ignores emits after close', () async {
      final bloc = _TestBloc()..add(_IncEvent(7));
      await Future<void>.delayed(const Duration(milliseconds: 20));
      expect(bloc.state, 7);
      await bloc.close();
      expect(bloc.isClosed, isTrue);
    });

    test('debounce emits only latest event within window', () async {
      final bloc =
          _TestBloc(
              transformer: BlocEventTransformers.debounce<_IncEvent>(
                const Duration(milliseconds: 30),
              ),
            )
            ..add(_IncEvent(1))
            ..add(_IncEvent(2))
            ..add(_IncEvent(3));
      await Future<void>.delayed(const Duration(milliseconds: 80));
      expect(bloc.state, 3);
      await bloc.close();
    });

    test(
      'throttle, restartable, and droppable transformers exist and run',
      () async {
        final throttled =
            _TestBloc(
                transformer: BlocEventTransformers.throttle<_IncEvent>(
                  const Duration(milliseconds: 40),
                ),
              )
              ..add(_IncEvent(10))
              ..add(_IncEvent(20));
        await Future<void>.delayed(const Duration(milliseconds: 20));
        expect(throttled.state, 10);
        await throttled.close();

        final restarted = _TestBloc(
          transformer: BlocEventTransformers.restartable<_IncEvent>(),
        )..add(_IncEvent(42));
        await Future<void>.delayed(const Duration(milliseconds: 20));
        expect(restarted.state, 42);
        await restarted.close();

        final dropped = _TestBloc(
          transformer: BlocEventTransformers.droppable<_IncEvent>(),
        )..add(_IncEvent(99));
        await Future<void>.delayed(const Duration(milliseconds: 20));
        expect(dropped.state, 99);
        await dropped.close();
      },
    );
  });

  group('AsyncViewState', () {
    test('models all 5 AsyncStatus values', () {
      expect(
        AsyncStatus.values,
        containsAll(const [
          AsyncStatus.initial,
          AsyncStatus.loading,
          AsyncStatus.empty,
          AsyncStatus.success,
          AsyncStatus.failure,
        ]),
      );

      const initial = AsyncViewState<String>();
      expect(initial.status, AsyncStatus.initial);
      final loaded = initial.copyWith(status: AsyncStatus.success, data: 'ok');
      expect(loaded.data, 'ok');
      final failed = initial.copyWith(
        status: AsyncStatus.failure,
        errorCode: 'ERR_1',
        errorMessage: 'boom',
      );
      expect(failed.errorCode, 'ERR_1');
    });
  });
}
