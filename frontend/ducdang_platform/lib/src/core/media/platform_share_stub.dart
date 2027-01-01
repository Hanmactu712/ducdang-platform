import 'media_payload.dart';

/// Fallback share implementation for unsupported platforms.
Future<void> sharePlatformMedia(MediaPayload payload) async {
  throw UnsupportedError(
    'Sharing "${payload.fileName}" is not supported on this platform.',
  );
}
