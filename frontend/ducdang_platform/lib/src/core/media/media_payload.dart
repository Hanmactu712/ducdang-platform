import 'dart:typed_data';

import 'package:equatable/equatable.dart';
import 'package:meta/meta.dart';

/// Immutable payload descriptor for sharing, saving, or copying exported artifacts.
///
@immutable
class MediaPayload extends Equatable {
  /// Creates a [MediaPayload].
  const MediaPayload({
    required this.bytes,
    required this.fileName,
    required this.mimeType,
    this.textContent,
    this.canCopy = false,
  });

  /// Raw encoded bytes.
  final Uint8List bytes;

  /// Target file name including extension (e.g. `'receipt-1001.txt'`).
  final String fileName;

  /// MIME type (e.g. `'text/plain; charset=utf-8'`).
  final String mimeType;

  /// Optional plain-text representation for copy/share operations.
  final String? textContent;

  /// Whether copy operations are supported for this payload.
  final bool canCopy;

  @override
  List<Object?> get props => [bytes, fileName, mimeType, textContent, canCopy];
}
