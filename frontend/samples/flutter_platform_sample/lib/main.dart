import 'package:material_ui/material_ui.dart';

import 'app/sample_app.dart';

/// Entry point for the standalone sandboxed multi-platform reference app.
///
/// Boots 100% self-contained by default; set `--dart-define=SAMPLE_USE_LIVE_FIREBASE=true`
/// when supplying live Firebase configuration.
///
void main() {
  WidgetsFlutterBinding.ensureInitialized();
  runApp(const SampleApp());
}
