import 'package:flutter/material.dart';
import '../../../../components.dart';

import '../../domain/entities/auth_entities.dart';

/// Vertical stack of accessible federated sign-in buttons (Google, Facebook,
/// built-in Apple).
///
class AuthProviderButtonStack extends StatelessWidget {
  /// Creates an [AuthProviderButtonStack].
  const AuthProviderButtonStack({
    required this.providers,
    required this.onProviderSelected,
    this.isBusy = false,
    super.key,
  });

  /// Enabled federated providers to display.
  final Iterable<AuthProviderType> providers;

  /// Invoked when the user selects a provider button.
  final ValueChanged<AuthProviderType> onProviderSelected;

  /// Disables buttons while an auth request is in flight.
  final bool isBusy;

  @override
  Widget build(BuildContext context) {
    final federated = providers
        .where(
          (p) =>
              p == AuthProviderType.google ||
              p == AuthProviderType.facebook ||
              p == AuthProviderType.apple,
        )
        .toList(growable: false);
    if (federated.isEmpty) {
      return const SizedBox.shrink();
    }
    return Column(
      crossAxisAlignment: CrossAxisAlignment.stretch,
      children: [
        for (final provider in federated)
          Padding(
            padding: const EdgeInsets.only(bottom: 8),
            child: PlatformButton(
              label: _labelFor(provider),
              variant: PlatformButtonVariant.secondary,
              expand: true,
              icon: _iconFor(provider),
              onPressed: isBusy ? null : () => onProviderSelected(provider),
            ),
          ),
      ],
    );
  }

  String _labelFor(AuthProviderType provider) => switch (provider) {
        AuthProviderType.google => 'Continue with Google',
        AuthProviderType.facebook => 'Continue with Facebook',
        AuthProviderType.apple => 'Continue with Apple',
        AuthProviderType.emailPassword || AuthProviderType.anonymous => '',
      };

  IconData _iconFor(AuthProviderType provider) => switch (provider) {
        AuthProviderType.google => Icons.g_mobiledata,
        AuthProviderType.facebook => Icons.facebook,
        AuthProviderType.apple => Icons.apple,
        AuthProviderType.emailPassword ||
        AuthProviderType.anonymous =>
          Icons.login,
      };
}
