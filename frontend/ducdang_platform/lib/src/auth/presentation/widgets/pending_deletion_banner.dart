import 'package:material_ui/material_ui.dart';

import '../../../../components.dart';

/// Banner displayed when an account is in a reversible deletion grace period.
///
class PendingDeletionBanner extends StatelessWidget {
  /// Creates a [PendingDeletionBanner].
  const PendingDeletionBanner({
    required this.message,
    this.onRestore,
    this.restoreLabel = 'Restore account',
    super.key,
  });

  /// Localized grace-window notice.
  final String message;

  /// Optional restore action callback.
  final VoidCallback? onRestore;

  /// Label for the restore CTA.
  final String restoreLabel;

  @override
  Widget build(BuildContext context) {
    return PlatformBanner(
      title: 'Account deletion scheduled',
      message: message,
      tone: PlatformBannerTone.warning,
      action: onRestore != null
          ? PlatformButton(
              label: restoreLabel,
              variant: PlatformButtonVariant.text,
              onPressed: onRestore,
            )
          : null,
    );
  }
}
