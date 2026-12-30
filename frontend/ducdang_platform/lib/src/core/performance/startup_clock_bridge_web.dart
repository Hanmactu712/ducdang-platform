import 'package:web/web.dart' as web;

/// Web startup mark recorder emitting into `window.performance.mark`.
void recordPlatformStartupMark(String label) {
  try {
    web.window.performance.mark(label);
  } on Object {
    // Ignore restricted/unsupported performance API environments.
  }
}
