import 'package:material_ui/material_ui.dart';
import 'package:url_launcher/url_launcher.dart';

/// Self-hosted MoIT verification badge opening `https://online.gov.vn/...` externally.
///
/// Never hotlinks external CDNs (`img-src 'self'` CSP safe).
///
class MoitBadgeButton extends StatelessWidget {
  /// Creates a [MoitBadgeButton].
  const MoitBadgeButton({
    required this.verificationUrl,
    this.badgeImageProvider,
    this.semanticLabel = 'Verified with Ministry of Industry and Trade',
    super.key,
  });

  /// Official `https://online.gov.vn/...` verification URL.
  final Uri verificationUrl;

  /// Optional custom self-hosted seal provider for `approved` production apps.
  final ImageProvider? badgeImageProvider;

  /// Accessible description for screen readers.
  final String semanticLabel;

  @override
  Widget build(BuildContext context) {
    final image =
        badgeImageProvider ??
        const AssetImage(
          'assets/images/moit_badge.png',
          package: 'ducdang_platform',
        );
    return Semantics(
      link: true,
      label: semanticLabel,
      child: InkWell(
        onTap: () => launchUrl(
          verificationUrl,
          mode: LaunchMode.externalApplication,
        ),
        child: Image(
          image: image,
          height: 44,
          fit: BoxFit.contain,
          semanticLabel: semanticLabel,
        ),
      ),
    );
  }
}
