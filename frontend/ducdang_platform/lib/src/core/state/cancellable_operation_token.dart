/// Lightweight cancellation token passed to guarded async operations.
///
class CancellableOperationToken {
  bool _isCancelled = false;
  final List<void Function()> _callbacks = <void Function()>[];

  /// Whether cancellation has been requested.
  bool get isCancelled => _isCancelled;

  /// Registers [callback] to execute immediately if cancelled or when [cancel] runs.
  void onCancel(void Function() callback) {
    if (_isCancelled) {
      callback();
      return;
    }
    _callbacks.add(callback);
  }

  /// Marks this token cancelled and invokes registered callbacks once.
  void cancel() {
    if (_isCancelled) return;
    _isCancelled = true;
    final pending = List<void Function()>.of(_callbacks);
    _callbacks.clear();
    for (final cb in pending) {
      cb();
    }
  }
}
