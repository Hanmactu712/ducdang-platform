import 'package:material_ui/material_ui.dart';

import '../../../../components.dart';

/// Gate view prompting the user to verify their email address before accessing
/// protected or mandatory-2FA features.
///
class EmailVerificationGateView extends StatelessWidget {
  /// Creates an [EmailVerificationGateView].
  const EmailVerificationGateView({
    required this.maskedEmail,
    required this.onResendVerification,
    required this.onRefreshStatus,
    this.onSignOut,
    super.key,
  });

  /// PII-masked recipient email label.
  final String maskedEmail;

  /// Callback resending the verification link.
  final VoidCallback onResendVerification;

  /// Callback refreshing account verification status.
  final VoidCallback onRefreshStatus;

  /// Optional sign-out callback.
  final VoidCallback? onSignOut;

  @override
  Widget build(BuildContext context) {
    return Padding(
      padding: const EdgeInsets.all(24),
      child: Column(
        mainAxisSize: MainAxisSize.min,
        crossAxisAlignment: CrossAxisAlignment.stretch,
        children: [
          Text(
            'Verify your email',
            style: Theme.of(context).textTheme.headlineSmall,
          ),
          const SizedBox(height: 8),
          Text('We sent a verification link to $maskedEmail.'),
          const SizedBox(height: 16),
          PlatformButton(
            label: 'I have verified',
            expand: true,
            onPressed: onRefreshStatus,
          ),
          const SizedBox(height: 8),
          PlatformButton(
            label: 'Resend link',
            variant: PlatformButtonVariant.secondary,
            expand: true,
            onPressed: onResendVerification,
          ),
          if (onSignOut != null)
            PlatformButton(
              label: 'Sign out',
              variant: PlatformButtonVariant.text,
              onPressed: onSignOut,
            ),
        ],
      ),
    );
  }
}
