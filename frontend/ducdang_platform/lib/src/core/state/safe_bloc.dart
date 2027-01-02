import 'dart:async';

import 'package:flutter_bloc/flutter_bloc.dart';

import 'managed_resource_mixin.dart';

/// Closed-safe [Bloc] base providing [safeEmit], [onSafe], and deterministic
/// resource disposal in [close].
///
abstract class SafeBloc<E, S> extends Bloc<E, S> with ManagedResourceMixin {
  /// Creates a [SafeBloc] starting with [initialState].
  // ignore: matching_super_parameters
  new(super.initialState);

  /// Emits [state] only if the bloc is open and [emit] is not done.
  void safeEmit(Emitter<S> emit, S state) {
    if (isClosed || emit.isDone) return;
    emit(state);
  }

  /// Registers a closed-safe handler for events of type [T].
  void onSafe<T extends E>(
    FutureOr<void> Function(T event, Emitter<S> emit) handler, {
    EventTransformer<T>? transformer,
  }) {
    on<T>(
      (event, emit) async {
        if (isClosed || emit.isDone) return;
        await handler(event, emit);
      },
      transformer: transformer,
    );
  }

  @override
  Future<void> close() {
    unawaited(releaseManagedResources());
    return super.close();
  }
}
