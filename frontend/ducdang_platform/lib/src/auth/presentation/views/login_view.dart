import 'package:material_ui/material_ui.dart';

import '../../../../components.dart';

import '../../domain/entities/auth_entities.dart';
import '../widgets/auth_provider_button_stack.dart';

/// Turnkey sign-in view supporting email/password, federated providers,
/// anonymous guest entry, password reset, and registration navigation.
///
class LoginView extends StatefulWidget {
  /// Creates a [LoginView].
  const LoginView({
    required this.onSignInWithEmail,
    this.enabledProviders = const <AuthProviderType>{
      AuthProviderType.emailPassword,
      AuthProviderType.google,
      AuthProviderType.apple,
    },
    this.onSignInWithProvider,
    this.onContinueAsGuest,
    this.onOpenRegister,
    this.onOpenForgotPassword,
    this.errorMessage,
    this.isBusy = false,
    this.title = 'Sign in',
    super.key,
  });

  /// Callback submitting email & password.
  final Future<void> Function(String email, String password) onSignInWithEmail;

  /// Enabled auth providers.
  final Set<AuthProviderType> enabledProviders;

  /// Optional federated sign-in callback.
  final ValueChanged<AuthProviderType>? onSignInWithProvider;

  /// Optional anonymous guest callback.
  final VoidCallback? onContinueAsGuest;

  /// Optional navigation callback to register.
  final VoidCallback? onOpenRegister;

  /// Optional navigation callback to password reset.
  final VoidCallback? onOpenForgotPassword;

  /// Optional localized error message.
  final String? errorMessage;

  /// Disables inputs while submitting.
  final bool isBusy;

  /// Heading label.
  final String title;

  @override
  State<LoginView> createState() => _LoginViewState();
}

class _LoginViewState extends State<LoginView> {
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
            widget.title,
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
          if (widget.enabledProviders.contains(
            AuthProviderType.emailPassword,
          )) ...[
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
              label: 'Sign in',
              expand: true,
              isLoading: widget.isBusy,
              onPressed: widget.isBusy
                  ? null
                  : () => widget.onSignInWithEmail(
                      _email.text.trim(),
                      _password.text,
                    ),
            ),
            if (widget.onOpenForgotPassword != null)
              Align(
                alignment: Alignment.centerRight,
                child: PlatformButton(
                  label: 'Forgot password?',
                  variant: PlatformButtonVariant.text,
                  onPressed: widget.onOpenForgotPassword,
                ),
              ),
          ],
          if (widget.onSignInWithProvider != null) ...[
            const SizedBox(height: 12),
            AuthProviderButtonStack(
              providers: widget.enabledProviders,
              isBusy: widget.isBusy,
              onProviderSelected: widget.onSignInWithProvider!,
            ),
          ],
          if (widget.onContinueAsGuest != null)
            PlatformButton(
              label: 'Continue as guest',
              variant: PlatformButtonVariant.text,
              onPressed: widget.isBusy ? null : widget.onContinueAsGuest,
            ),
          if (widget.onOpenRegister != null)
            PlatformButton(
              label: 'Create an account',
              variant: PlatformButtonVariant.text,
              onPressed: widget.isBusy ? null : widget.onOpenRegister,
            ),
        ],
      ),
    );
  }
}
