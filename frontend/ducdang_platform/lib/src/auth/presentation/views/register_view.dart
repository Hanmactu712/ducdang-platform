import 'package:material_ui/material_ui.dart';

import '../../../../components.dart';

/// Turnkey permanent-account registration view supporting email/password.
///
class RegisterView extends StatefulWidget {
  /// Creates a [RegisterView].
  const RegisterView({
    required this.onRegister,
    this.onBackToLogin,
    this.errorMessage,
    this.isBusy = false,
    super.key,
  });

  /// Callback submitting email & password.
  final Future<void> Function(String email, String password) onRegister;

  /// Optional callback returning to the login screen.
  final VoidCallback? onBackToLogin;

  /// Optional localized error text.
  final String? errorMessage;

  /// Disables inputs while submitting.
  final bool isBusy;

  @override
  State<RegisterView> createState() => _RegisterViewState();
}

class _RegisterViewState extends State<RegisterView> {
  final TextEditingController _email = TextEditingController();
  final TextEditingController _password = TextEditingController();

  @override
  void dispose() {
    _email.dispose();
    _password.dispose();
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
            'Create account',
            style: Theme.of(context).textTheme.headlineSmall,
          ),
          const SizedBox(height: 16),
          if (widget.errorMessage != null) ...[
            PlatformBanner(
              message: widget.errorMessage!,
              tone: PlatformBannerTone.danger,
            ),
            const SizedBox(height: 12),
          ],
          PlatformTextField(
            label: 'Email',
            controller: _email,
            keyboardType: TextInputType.emailAddress,
          ),
          const SizedBox(height: 12),
          PlatformTextField(
            label: 'Password',
            controller: _password,
            obscureText: true,
          ),
          const SizedBox(height: 16),
          PlatformButton(
            label: 'Create account',
            expand: true,
            isLoading: widget.isBusy,
            onPressed: widget.isBusy
                ? null
                : () => widget.onRegister(
                    _email.text.trim(),
                    _password.text,
                  ),
          ),
          if (widget.onBackToLogin != null)
            PlatformButton(
              label: 'Back to sign in',
              variant: PlatformButtonVariant.text,
              onPressed: widget.onBackToLogin,
            ),
        ],
      ),
    );
  }
}
