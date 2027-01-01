import 'package:material_ui/material_ui.dart';

import '../../../../components.dart';

import '../../domain/entities/auth_entities.dart';

/// Sheet prompting anonymous users to link a permanent account before checkout or 2FA.
///
class AccountLinkingSheet extends StatelessWidget {
  /// Creates an [AccountLinkingSheet].
  const AccountLinkingSheet({
    required this.providers,
    required this.onLinkProvider,
    this.title = 'Link a permanent account',
    this.message = 'Sign in or link an account to continue securely.',
    super.key,
  });

  /// Enabled permanent providers offered for linking.
  final List<AuthProviderType> providers;

  /// Callback invoked with the selected provider.
  final ValueChanged<AuthProviderType> onLinkProvider;

  /// Heading label.
  final String title;

  /// Supporting explanation.
  final String message;

  @override
  Widget build(BuildContext context) {
    return Padding(
      padding: const EdgeInsets.all(24),
      child: Column(
        mainAxisSize: MainAxisSize.min,
        crossAxisAlignment: CrossAxisAlignment.stretch,
        children: [
          Text(title, style: Theme.of(context).textTheme.titleLarge),
          const SizedBox(height: 8),
          Text(message),
          const SizedBox(height: 16),
          for (final provider in providers)
            Padding(
              padding: const EdgeInsets.only(bottom: 8),
              child: PlatformButton(
                label: 'Continue with ${provider.name}',
                variant: PlatformButtonVariant.secondary,
                expand: true,
                onPressed: () => onLinkProvider(provider),
              ),
            ),
        ],
      ),
    );
  }
}
