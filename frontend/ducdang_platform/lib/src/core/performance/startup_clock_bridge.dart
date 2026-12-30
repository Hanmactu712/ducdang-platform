import 'startup_clock_bridge_stub.dart'
    if (dart.library.js_interop) 'startup_clock_bridge_web.dart'
    if (dart.library.io) 'startup_clock_bridge_io.dart';

/// Cross-platform bridge emitting named startup marks to native/browser perf timelines.
///
abstract final class StartupClockBridge {
  /// Records [label] on the host performance timeline when supported.
  static void recordMark(String label) => recordPlatformStartupMark(label);
}
