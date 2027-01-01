import 'package:firebase_core/firebase_core.dart';
import 'package:material_ui/material_ui.dart';

import 'app/sample_app.dart';
import 'firebase_options.dart';

const bool _useLiveFirebase = bool.fromEnvironment('SAMPLE_USE_LIVE_FIREBASE');

/// Entry point for the standalone sandboxed multi-platform reference app.
///
/// Boots 100% self-contained by default; set `--dart-define=SAMPLE_USE_LIVE_FIREBASE=true`
/// when supplying live Firebase configuration (with self-hosted Firebase Web SDK
/// assets on Web to satisfy the strict no-CDN CSP).
///
Future<void> main() async {
  WidgetsFlutterBinding.ensureInitialized();

  if (_useLiveFirebase) {
    await Firebase.initializeApp(
      options: DefaultFirebaseOptions.currentPlatform,
    );
  }

  runApp(const SampleApp());
}
