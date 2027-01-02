import 'package:share_plus/share_plus.dart';

import 'media_payload.dart';

/// Shares [payload] via the native platform share sheet backed by `share_plus`.
Future<void> sharePlatformMedia(MediaPayload payload) async {
  final text = payload.textContent;
  if (text != null && text.isNotEmpty) {
    await SharePlus.instance.share(ShareParams(text: text));
    return;
  }
  await SharePlus.instance.share(
    ShareParams(
      files: [
        XFile.fromData(
          payload.bytes,
          mimeType: payload.mimeType,
          name: payload.fileName,
        ),
      ],
    ),
  );
}
