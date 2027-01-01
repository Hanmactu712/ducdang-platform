import 'package:material_ui/material_ui.dart';

import '../../../../components.dart';

/// Turnkey password reset request view.
///
class PasswordResetView extends StatefulWidget {
  /// Creates a [PasswordResetView].
  const PasswordResetView({
    required this.onSubmitEmail,
    super.key,
  });

  /// Callback sending the reset email.
  final Future<void> Function(String email) onSubmitEmail;

  @override
  State<PasswordResetView> createState() => _PasswordResetViewState();
}

class _PasswordResetViewState extends State<PasswordResetView> {
  final TextEditingController _email = TextEditingController();
  bool _sent = false;

  @override
  void dispose() {
    _email.dispose();
    super.dispose();
  }

  @override
  Widget build(BuildContext context) {
    return Padding(
      padding: const EdgeInsets.all(24),
      child: Column(
        mainAxisSize: MainAxisSize.min,
        crossAxisAlignment: CrossAxisAlignment.stretch,
        children: [
          Text(
            'Reset password',
            style: Theme.of(context).textTheme.headlineSmall,
          ),
          const SizedBox(height: 16),
          if (_sent)
            const PlatformBanner(
              message: 'If the email exists, a reset link has been sent.',
              tone: PlatformBannerTone.success,
            )
          else ...[
            PlatformTextField(
              label: 'Email',
              controller: _email,
              keyboardType: TextInputType.emailAddress,
            ),
            const SizedBox(height: 16),
            PlatformButton(
              label: 'Send reset link',
              expand: true,
              onPressed: () async {
                await widget.onSubmitEmail(_email.text.trim());
                if (mounted) setState(() => _sent = true);
              },
            ),
          ],
        ],
      ),
    );
  }
}
