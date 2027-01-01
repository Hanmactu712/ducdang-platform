import 'package:material_ui/material_ui.dart';

import '../../../../components.dart';

/// Displays App Store / Google Play auto-renewal subscription disclosure and
/// OS subscription management link.
///
class IapSubscriptionDisclosure extends StatelessWidget {
  /// Creates an [IapSubscriptionDisclosure].
  const IapSubscriptionDisclosure({
    required this.disclosureText,
    this.managementUrl,
    this.onManageSubscription,
    super.key,
  });

  /// Auto-renewal terms copy.
  final String disclosureText;

  /// Optional OS subscription management URL (`apps.apple.com` / `play.google.com`).
  final Uri? managementUrl;

  /// Optional callback invoked when the user taps the manage link.
  final VoidCallback? onManageSubscription;

  @override
  Widget build(BuildContext context) {
    return Column(
      crossAxisAlignment: CrossAxisAlignment.start,
      mainAxisSize: MainAxisSize.min,
      children: [
        Text(
          disclosureText,
          style: Theme.of(context).textTheme.bodySmall,
        ),
        if (managementUrl != null)
          PlatformButton(
            label: 'Manage subscription',
            variant: PlatformButtonVariant.text,
            onPressed: onManageSubscription,
          ),
      ],
    );
  }
}
