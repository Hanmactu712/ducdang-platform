import 'dart:async';

/// Simple cancelable debounce utility for imperative callbacks.
///
class Debouncer {
  /// Creates a [Debouncer] with the given [delay].
  Debouncer(this.delay);

  /// Delay duration before invoking the latest callback.
  final Duration delay;

  Timer? _timer;

  /// Schedules [action] to run after [delay], cancelling any prior pending call.
  void run(void Function() action) {
    _timer?.cancel();
    _timer = Timer(delay, action);
  }

  /// Cancels any pending callback without executing it.
  void cancel() {
    _timer?.cancel();
    _timer = null;
  }

  /// Releases timer resources.
  void dispose() => cancel();
}
