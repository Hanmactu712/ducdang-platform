import 'package:material_ui/material_ui.dart';

/// Reusable settings section container card.
///
class SettingsSection extends StatelessWidget {
  /// Creates a [SettingsSection].
  const SettingsSection({
    required this.title,
    required this.children,
    this.subtitle,
    super.key,
  });

  /// Section heading label.
  final String title;

  /// Optional supporting subtitle.
  final String? subtitle;

  /// Section rows/controls.
  final List<Widget> children;

  @override
  Widget build(BuildContext context) {
    final theme = Theme.of(context);
    return Card(
      margin: const EdgeInsets.symmetric(vertical: 8),
      child: Padding(
        padding: const EdgeInsets.all(16),
        child: Column(
          crossAxisAlignment: CrossAxisAlignment.stretch,
          children: [
            Text(title, style: theme.textTheme.titleMedium),
            if (subtitle != null) ...[
              const SizedBox(height: 4),
              Text(subtitle!, style: theme.textTheme.bodySmall),
            ],
            const SizedBox(height: 12),
            ...children,
          ],
        ),
      ),
    );
  }
}
