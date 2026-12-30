import 'package:file_saver/file_saver.dart';
import 'package:flutter/services.dart';
import 'package:share_plus/share_plus.dart';

import 'media_export_service.dart';
import 'media_payload.dart';

/// Default [MediaExportService] backed by `file_saver`, `share_plus`, and clipboard.
///
class DefaultMediaExportService implements MediaExportService {
  /// Creates a [DefaultMediaExportService].
  const DefaultMediaExportService();

  @override
  Future<void> share(MediaPayload payload) async {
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

  @override
  Future<String?> save(MediaPayload payload) async {
    final dotIndex = payload.fileName.lastIndexOf('.');
    final name = dotIndex > 0
        ? payload.fileName.substring(0, dotIndex)
        : payload.fileName;
    final ext = dotIndex > 0 ? payload.fileName.substring(dotIndex + 1) : 'txt';
    return FileSaver.instance.saveFile(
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
