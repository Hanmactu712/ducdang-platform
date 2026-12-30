import 'dart:async';

/// Broadcasts connectivity-restored events so live streams and WebSockets can reconnect.
///
class ConnectivityRestoredMonitor {
  final StreamController<void> _controller = StreamController<void>.broadcast();

  /// Fires whenever network connectivity is restored.
  Stream<void> get onRestored => _controller.stream;

  /// Manually signals connectivity restoration (used by platform hooks and tests).
  void notifyRestored() {
    if (!_controller.isClosed) {
      _controller.add(null);
    }
  }

  /// Releases underlying resources.
  Future<void> dispose() => _controller.close();
}
