import 'package:material_ui/material_ui.dart';

import '../../../../components.dart';

/// Modal dialog informing the user their session expired or was revoked on
/// another tab/device.
///
class SessionExpiredDialog extends StatelessWidget {
  /// Creates a [SessionExpiredDialog].
  const SessionExpiredDialog({
    required this.onSignInAgain,
    this.title = 'Session expired',
    this.message = 'Your session is no longer active. Please sign in again.',
    this.actionLabel = 'Sign in',
    super.key,
  });

  /// Callback routing the user back to the sign-in screen.
  final VoidCallback onSignInAgain;

  /// Dialog heading.
  final String title;

  /// Explanation copy.
  final String message;

  /// Action button text.
  final String actionLabel;

  @override
  Widget build(BuildContext context) {
    return AlertDialog(
      title: Text(title),
      content: Text(message),
      actions: [
        PlatformButton(
          label: actionLabel,
          onPressed: () {
            Navigator.of(context).pop();
            onSignInAgain();
          },
        ),
      ],
    );
  }
}
