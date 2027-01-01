import 'package:material_ui/material_ui.dart';

import '../design/tokens.dart';

/// Lightweight empty-state placeholder widget.
///
class PlatformEmptyState extends StatelessWidget {
  /// Creates a [PlatformEmptyState].
  const PlatformEmptyState({
    required this.title,
    this.subtitle,
    this.icon = Icons.inbox_outlined,
    this.action,
    super.key,
  });

  /// Primary heading.
  final String title;

  /// Optional supporting text.
  final String? subtitle;

  /// Leading icon.
  final IconData icon;

  /// Optional action button widget.
  final Widget? action;

  @override
  Widget build(BuildContext context) {
    final theme = Theme.of(context);
    return Center(
      child: Padding(
        padding: const EdgeInsets.all(PlatformSpacing.xl),
        child: Column(
          mainAxisSize: MainAxisSize.min,
          children: [
            Icon(icon, size: 40, color: theme.colorScheme.outline),
            const SizedBox(height: PlatformSpacing.md),
            Text(
              title,
              style: theme.textTheme.titleMedium,
              textAlign: TextAlign.center,
            ),
            if (subtitle != null) ...[
              const SizedBox(height: PlatformSpacing.xs),
              Text(
                subtitle!,
                style: theme.textTheme.bodyMedium,
                textAlign: TextAlign.center,
              ),
            ],
            if (action != null) ...[
              const SizedBox(height: PlatformSpacing.lg),
              action!,
            ],
          ],
        ),
      ),
    );
  }
}
