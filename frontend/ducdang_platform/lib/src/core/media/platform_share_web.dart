import 'dart:js_interop';

import 'package:file_saver/file_saver.dart';
import 'package:flutter/services.dart';
import 'package:web/web.dart' as web;

import 'media_payload.dart';

/// Shares [payload] via the Web Share API when available, falling back to
/// clipboard copy for text payloads or browser download for binary data.
Future<void> sharePlatformMedia(MediaPayload payload) async {
  final text = payload.textContent;
  final web.ShareData data;
  if (text != null && text.isNotEmpty) {
    data = web.ShareData(text: text);
  } else {
    final file = web.File(
      <web.BlobPart>[payload.bytes.toJS].toJS,
      payload.fileName,
      web.FilePropertyBag(type: payload.mimeType),
    );
    data = web.ShareData(files: <web.File>[file].toJS);
  }

  try {
    if (web.window.navigator.canShare(data)) {
      await web.window.navigator.share(data).toDart;
      return;
    }
  } on Object {
    // Fall through when the Web Share API is unavailable or blocked.
  }

  if (text != null && text.isNotEmpty) {
    await Clipboard.setData(ClipboardData(text: text));
    return;
  }

  final dotIndex = payload.fileName.lastIndexOf('.');
  final name = dotIndex > 0
      ? payload.fileName.substring(0, dotIndex)
      : payload.fileName;
  final ext = dotIndex > 0 ? payload.fileName.substring(dotIndex + 1) : 'txt';
  await FileSaver.instance.saveFile(
    name: name,
    bytes: payload.bytes,
    fileExtension: ext,
  );
}
