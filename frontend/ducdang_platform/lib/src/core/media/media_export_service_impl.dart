import 'package:file_saver/file_saver.dart';
import 'package:flutter/services.dart';

import 'media_export_service.dart';
import 'media_payload.dart';
import 'platform_share_stub.dart'
    if (dart.library.js_interop) 'platform_share_web.dart'
    if (dart.library.io) 'platform_share_io.dart';

/// Default [MediaExportService] backed by `file_saver`, conditional platform
/// sharing (`share_plus` on IO, Web Share API on Web), and clipboard.
class DefaultMediaExportService implements MediaExportService {
  /// Creates a [DefaultMediaExportService].
  const new();

  @override
  Future<void> share(MediaPayload payload) => sharePlatformMedia(payload);

  @override
  Future<String?> save(MediaPayload payload) async {
    final dotIndex = payload.fileName.lastIndexOf('.');
    final name = dotIndex > 0
        ? payload.fileName.substring(0, dotIndex)
        : payload.fileName;
    final ext = dotIndex > 0 ? payload.fileName.substring(dotIndex + 1) : 'txt';
    return await FileSaver.instance.saveFile(
      name: name,
      bytes: payload.bytes,
      fileExtension: ext,
    );
  }

  @override
  Future<void> copy(MediaPayload payload) async {
    if (!payload.canCopy || payload.textContent == null) {
      throw UnsupportedError('Payload "${payload.fileName}" is not copyable.');
    }
    await Clipboard.setData(ClipboardData(text: payload.textContent!));
  }
}
