import 'dart:async';

import 'package:flutter_bloc/flutter_bloc.dart';

import 'managed_resource_mixin.dart';

/// Closed-safe [Cubit] base that silently drops post-close emissions and
/// automatically disposes registered resources in [close].
///
abstract class SafeCubit<S> extends Cubit<S> with ManagedResourceMixin {
  /// Creates a [SafeCubit] starting with [initialState].
  // ignore: matching_super_parameters
  new(super.initialState);

  /// Emits [state] only if this cubit has not been closed.
  void safeEmit(S state) {
    if (isClosed) return;
    super.emit(state);
  }

  @override
  void emit(S state) => safeEmit(state);

  @override
  Future<void> close() {
    unawaited(releaseManagedResources());
    return super.close();
  }
}
