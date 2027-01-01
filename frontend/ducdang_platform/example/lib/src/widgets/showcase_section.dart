import 'package:ducdang_platform/ducdang_platform.dart';
import 'package:material_ui/material_ui.dart';

/// Consistent titled card section used across every showcase page.
class ShowcaseSection extends StatelessWidget {
  /// Creates a [ShowcaseSection].
  const new({
    required this.title,
    required this.child,
    this.subtitle,
    this.barrelTag,
    this.trailing,
    super.key,
  });

  /// Section heading.
  final String title;

  /// Optional descriptive caption under [title].
  final String? subtitle;

  /// Optional pill label naming the public barrel (e.g. `core.dart`).
  final String? barrelTag;

  /// Optional trailing action widget aligned with the header.
  final Widget? trailing;

  /// Section body content.
  final Widget child;

  @override
  Widget build(BuildContext context) {
    final theme = Theme.of(context);
    return PlatformCard(
      child: Column(
        crossAxisAlignment: CrossAxisAlignment.stretch,
        children: [
          Row(
            crossAxisAlignment: CrossAxisAlignment.start,
            children: [
              Expanded(
                child: Column(
                  crossAxisAlignment: CrossAxisAlignment.start,
                  children: [
                    Wrap(
                      spacing: PlatformSpacing.sm,
                      runSpacing: PlatformSpacing.xs,
                      crossAxisAlignment: WrapCrossAlignment.center,
                      children: [
                        Text(
                          title,
                          style: theme.textTheme.titleMedium?.copyWith(
                            fontWeight: FontWeight.w600,
                          ),
                        ),
                        if (barrelTag != null)
                          PlatformStatusBadge(
                            label: barrelTag!,
                            color: theme.colorScheme.primary,
                          ),
                      ],
                    ),
                    if (subtitle != null) ...[
                      const SizedBox(height: PlatformSpacing.xs),
                      Text(
                        subtitle!,
                        style: theme.textTheme.bodySmall?.copyWith(
                          color: theme.colorScheme.onSurfaceVariant,
                        ),
                      ),
                    ],
                  ],
                ),
              ),
              if (trailing != null) ...[
                const SizedBox(width: PlatformSpacing.sm),
                trailing!,
              ],
            ],
          ),
          const SizedBox(height: PlatformSpacing.md),
          child,
        ],
      ),
    );
  }
}

/// Compact key-value readout row used inside utility playgrounds.
class ShowcaseKeyValue extends StatelessWidget {
  /// Creates a [ShowcaseKeyValue].
  const new({
    required this.label,
    required this.value,
    this.monospace = false,
    super.key,
  });

  /// Field label.
  final String label;

  /// Field value.
  final String value;

  /// Whether to render [value] with [PlatformFonts.mono].
  final bool monospace;

  @override
  Widget build(BuildContext context) {
    final theme = Theme.of(context);
    return Padding(
      padding: const EdgeInsets.symmetric(vertical: 2),
      child: Row(
        crossAxisAlignment: CrossAxisAlignment.start,
        children: [
          SizedBox(
            width: 140,
            child: Text(
              label,
              style: theme.textTheme.bodySmall?.copyWith(
                color: theme.colorScheme.onSurfaceVariant,
                fontWeight: FontWeight.w600,
              ),
            ),
          ),
          Expanded(
            child: SelectableText(
              value,
              style: theme.textTheme.bodySmall?.copyWith(
                fontFamily: monospace ? PlatformFonts.mono : null,
              ),
            ),
          ),
        ],
      ),
    );
  }
}
