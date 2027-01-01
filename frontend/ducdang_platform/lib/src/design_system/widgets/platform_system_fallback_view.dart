import 'package:material_ui/material_ui.dart';

import 'platform_button.dart';

/// Standard fallback view for 404, unauthorized, or service-unavailable routes.
///
class PlatformSystemFallbackView extends StatelessWidget {
  /// Creates a [PlatformSystemFallbackView].
  const PlatformSystemFallbackView({
    required this.title,
    required this.message,
    this.icon = Icons.info_outline,
    this.actionLabel,
    this.onAction,
    super.key,
  });

  /// Primary status heading.
  final String title;

  /// Supporting explanation.
  final String message;

  /// Leading status icon.
  final IconData icon;

  /// Optional primary CTA label.
  final String? actionLabel;

  /// Optional primary CTA callback.
  final VoidCallback? onAction;

  @override
  Widget build(BuildContext context) {
    final theme = Theme.of(context);
    return Scaffold(
      body: Center(
        child: Padding(
          padding: const EdgeInsets.all(24),
          child: ConstrainedBox(
            constraints: const BoxConstraints(maxWidth: 420),
            child: Column(
              mainAxisSize: MainAxisSize.min,
              children: [
                Icon(icon, size: 48, color: theme.colorScheme.primary),
                const SizedBox(height: 16),
                Text(
                  title,
                  style: theme.textTheme.headlineSmall,
                  textAlign: TextAlign.center,
                ),
                const SizedBox(height: 8),
                Text(
                  message,
                  style: theme.textTheme.bodyMedium,
                  textAlign: TextAlign.center,
                ),
                if (actionLabel != null && onAction != null) ...[
                  const SizedBox(height: 20),
                  PlatformButton(label: actionLabel!, onPressed: onAction),
                ],
              ],
            ),
          ),
        ),
      ),
    );
  }
}
