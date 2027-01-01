import 'package:material_ui/material_ui.dart';

import '../../../../components.dart';

import '../../domain/entities/auth_entities.dart';

/// Account security view listing enrolled 2FA factors with add/remove actions.
///
class MfaManagementView extends StatelessWidget {
  /// Creates an [MfaManagementView].
  const MfaManagementView({
    required this.enrolledFactors,
    required this.onEnrollTotp,
    required this.onUnenrollFactor,
    this.supportResetUrl,
    super.key,
  });

  /// Currently enrolled factors.
  final List<MfaFactorInfo> enrolledFactors;

  /// Callback launching TOTP enrollment.
  final VoidCallback onEnrollTotp;

  /// Callback unenrolling a factor by UID.
  final ValueChanged<String> onUnenrollFactor;

  /// Optional support recovery URL when device is lost.
  final Uri? supportResetUrl;

  @override
  Widget build(BuildContext context) {
    return ListView(
      padding: const EdgeInsets.all(24),
      children: [
        Text(
          'Two-factor authentication',
          style: Theme.of(context).textTheme.headlineSmall,
        ),
        const SizedBox(height: 12),
        if (enrolledFactors.isEmpty)
          const PlatformEmptyState(
            title: 'No factors enrolled',
            subtitle: 'Add an authenticator app to protect your account.',
            icon: Icons.security_outlined,
          )
        else
          for (final factor in enrolledFactors)
            Padding(
              padding: const EdgeInsets.only(bottom: 8),
              child: PlatformCard(
                child: Row(
                  children: [
                    Icon(
                      factor.factorType == MfaFactorType.totp
                          ? Icons.phonelink_lock_outlined
                          : Icons.sms_outlined,
                    ),
                    const SizedBox(width: 12),
                    Expanded(child: Text(factor.displayName)),
                    PlatformButton(
                      label: 'Remove',
                      variant: PlatformButtonVariant.text,
                      onPressed: () => onUnenrollFactor(factor.uid),
                    ),
                  ],
                ),
              ),
            ),
        const SizedBox(height: 12),
        PlatformButton(
          label: 'Add authenticator app',
          expand: true,
          onPressed: onEnrollTotp,
        ),
        if (supportResetUrl != null) ...[
          const SizedBox(height: 12),
          Text(
            'Lost access? Recovery: $supportResetUrl',
            style: Theme.of(context).textTheme.bodySmall,
          ),
        ],
      ],
    );
  }
}
