import 'package:flutter/material.dart';
import '../../../../components.dart';

/// Modal dialog prompting recent re-authentication before sensitive security
/// mutations (e.g. TOTP enrollment or unenrollment).
///
class ReauthDialog extends StatelessWidget {
  /// Creates a [ReauthDialog].
  const ReauthDialog({
    required this.onReauthenticate,
    this.title = 'Confirm your identity',
    this.message =
        'For your security, please sign in again before changing two-factor settings.',
    this.confirmLabel = 'Re-authenticate',
    this.cancelLabel = 'Cancel',
    super.key,
  });

  /// Callback invoked when the user confirms re-authentication.
  final VoidCallback onReauthenticate;

  /// Dialog heading.
  final String title;

  /// Supporting explanation text.
  final String message;

  /// Primary action label.
  final String confirmLabel;

  /// Cancel action label.
  final String cancelLabel;

  @override
  Widget build(BuildContext context) {
    return AlertDialog(
      title: Text(title),
      content: Text(message),
      actions: [
        PlatformButton(
          label: cancelLabel,
          variant: PlatformButtonVariant.text,
          onPressed: () => Navigator.of(context).pop(false),
        ),
        PlatformButton(
          label: confirmLabel,
          onPressed: () {
            Navigator.of(context).pop(true);
            onReauthenticate();
          },
        ),
      ],
    );
  }
}
