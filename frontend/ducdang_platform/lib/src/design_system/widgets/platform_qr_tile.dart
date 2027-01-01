import 'package:material_ui/material_ui.dart';
import 'package:qr_flutter/qr_flutter.dart';

import '../design/tokens.dart';

/// Offline QR code tile for payment payloads and TOTP enrollment URIs.
///
class PlatformQrTile extends StatelessWidget {
  /// Creates a [PlatformQrTile].
  const PlatformQrTile({
    required this.data,
    this.size = 200,
    this.semanticsLabel = 'QR code',
    super.key,
  });

  /// Payload encoded inside the QR matrix.
  final String data;

  /// Logical square dimension in dp.
  final double size;

  /// Accessible description for screen readers.
  final String semanticsLabel;

  @override
  Widget build(BuildContext context) {
    return Semantics(
      image: true,
      label: semanticsLabel,
      child: Container(
        padding: const EdgeInsets.all(PlatformSpacing.md),
        decoration: BoxDecoration(
          color: Colors.white,
          borderRadius: BorderRadius.circular(PlatformRadii.md),
          border: Border.all(color: PlatformColors.lightBorder),
        ),
        child: QrImageView(
          data: data,
          size: size,
          backgroundColor: Colors.white,
        ),
      ),
    );
  }
}
