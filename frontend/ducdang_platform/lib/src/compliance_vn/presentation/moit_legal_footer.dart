import 'package:material_ui/material_ui.dart';

import '../domain/moit_entities.dart';
import 'moit_badge_button.dart';

/// Responsive persistent Vietnamese MoIT legal footer.
///
/// Renders nothing in [MoitComplianceMode.notRequired], omits the official seal
/// in [MoitComplianceMode.pendingReview], and renders the self-hosted badge
/// linking externally to `online.gov.vn` in [MoitComplianceMode.approved].
///
class MoitLegalFooter extends StatelessWidget {
  /// Creates a [MoitLegalFooter].
  const MoitLegalFooter({
    required this.mode,
    required this.entity,
    required this.onOpenDisclosure,
    this.badgeImageProvider,
    super.key,
  });

  /// Active 3-state MoIT mode.
  final MoitComplianceMode mode;

  /// Registered corporate legal entity profile.
  final LegalEntityProfile entity;

  /// Callback opening one of the 7 mandatory disclosure routes.
  final ValueChanged<DisclosureType> onOpenDisclosure;

  /// Optional production seal override for [MoitComplianceMode.approved].
  final ImageProvider? badgeImageProvider;

  @override
  Widget build(BuildContext context) {
    if (mode == MoitComplianceMode.notRequired) {
      return const SizedBox.shrink();
    }
    final theme = Theme.of(context);
    return Container(
      padding: const EdgeInsets.all(20),
      decoration: BoxDecoration(
        border: Border(
          top: BorderSide(color: theme.colorScheme.outlineVariant),
        ),
      ),
      child: Column(
        crossAxisAlignment: CrossAxisAlignment.start,
        children: [
          Wrap(
            spacing: 12,
            runSpacing: 4,
            children: [
              for (final type in DisclosureType.values)
                TextButton(
                  onPressed: () => onOpenDisclosure(type),
                  child: Text(type.defaultTitle),
                ),
            ],
          ),
          const SizedBox(height: 12),
          Text(entity.legalName, style: theme.textTheme.titleSmall),
          Text(
            'MST: ${entity.enterpriseCode} · ${entity.issuedDate} · ${entity.issuingAuthority}',
            style: theme.textTheme.bodySmall,
          ),
          Text(entity.registeredAddress, style: theme.textTheme.bodySmall),
          Text(
            'Hotline: ${entity.hotline} · Email: ${entity.supportEmail}',
            style: theme.textTheme.bodySmall,
          ),
          if (mode == MoitComplianceMode.approved &&
              entity.moitVerificationUrl != null) ...[
            const SizedBox(height: 12),
            MoitBadgeButton(
              verificationUrl: entity.moitVerificationUrl!,
              badgeImageProvider: badgeImageProvider,
            ),
          ],
          const SizedBox(height: 8),
          Text(
            '© ${entity.copyrightHolder}',
            style: theme.textTheme.labelSmall,
          ),
        ],
      ),
    );
  }
}
