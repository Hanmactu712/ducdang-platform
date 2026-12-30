import 'media_payload.dart';

/// Contract for exporting, saving, and copying receipts or media assets.
///
abstract interface class MediaExportService {
  /// Shares [payload] using the platform share sheet.
  Future<void> share(MediaPayload payload);

  /// Saves [payload] to device storage or browser download, returning the path or name.
  Future<String?> save(MediaPayload payload);

  /// Copies [payload] to the clipboard when [MediaPayload.canCopy] is `true`.
  Future<void> copy(MediaPayload payload);
}
