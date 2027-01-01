import 'package:material_ui/material_ui.dart';

import '../domain/moit_entities.dart';
import 'moit_badge_button.dart';

/// Store-safe mobile and Web hub linking all 7 public MoIT disclosure screens.
///
/// When [storeSafeMobile] is `true`, omits third-party gateway branding, fiat
/// pricing, and external Web purchase URLs while permitting the statutory
/// `online.gov.vn` link when [mode] is [MoitComplianceMode.approved].
///
class LegalInformationHubView extends StatelessWidget {
  /// Creates a [LegalInformationHubView].
  const LegalInformationHubView({
    required this.mode,
    required this.entity,
    required this.onOpenDisclosure,
    this.storeSafeMobile = false,
    this.badgeImageProvider,
    super.key,
  });

  /// Active MoIT compliance mode.
  final MoitComplianceMode mode;

  /// Corporate legal entity metadata.
  final LegalEntityProfile entity;

  /// Callback opening a selected disclosure route.
  final ValueChanged<DisclosureType> onOpenDisclosure;

  /// Enables App Store / Play Store safe copy when `true`.
  final bool storeSafeMobile;

  /// Optional production seal override for [MoitComplianceMode.approved].
  final ImageProvider? badgeImageProvider;

  @override
  Widget build(BuildContext context) {
    return Scaffold(
      appBar: AppBar(title: const Text('Legal & Information')),
      body: ListView(
        padding: const EdgeInsets.all(16),
        children: [
          for (final type in DisclosureType.values)
            ListTile(
              title: Text(type.defaultTitle),
              trailing: const Icon(Icons.chevron_right),
              onTap: () => onOpenDisclosure(type),
            ),
          const Divider(height: 32),
          Text(entity.legalName, style: Theme.of(context).textTheme.titleSmall),
          Text('MST: ${entity.enterpriseCode}'),
          Text(entity.registeredAddress),
          if (!storeSafeMobile) Text('Support: ${entity.supportEmail}'),
          if (mode == MoitComplianceMode.approved &&
              entity.moitVerificationUrl != null) ...[
            const SizedBox(height: 16),
            Align(
              alignment: Alignment.centerLeft,
              child: MoitBadgeButton(
                verificationUrl: entity.moitVerificationUrl!,
                badgeImageProvider: badgeImageProvider,
              ),
            ),
          ],
        ],
      ),
    );
  }
}
