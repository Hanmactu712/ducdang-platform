import 'package:material_ui/material_ui.dart';

import '../design/tokens.dart';
import 'platform_snack_bar.dart';

/// Monospace copyable reference row for transfer memos, order IDs, or setup keys.
///
class PlatformCopyableCodeRow extends StatelessWidget {
  /// Creates a [PlatformCopyableCodeRow].
  const PlatformCopyableCodeRow({
    required this.label,
    required this.value,
    required this.onCopy,
    this.copiedFeedback = 'Copied',
    super.key,
  });

  /// Field label displayed above or beside the value.
  final String label;

  /// Copyable code or reference text.
  final String value;

  /// Host copy callback (should delegate through `PlatformClipboardService`).
  final Future<void> Function(String value) onCopy;

  /// Snackbar feedback shown after copying succeeds.
  final String copiedFeedback;

  @override
  Widget build(BuildContext context) {
    final theme = Theme.of(context);
    return Container(
      padding: const EdgeInsets.symmetric(
        horizontal: PlatformSpacing.md,
        vertical: PlatformSpacing.sm,
      ),
      decoration: BoxDecoration(
        borderRadius: BorderRadius.circular(PlatformRadii.sm),
        border: Border.all(color: theme.colorScheme.outlineVariant),
      ),
      child: Row(
        children: [
          Expanded(
            child: Column(
              crossAxisAlignment: CrossAxisAlignment.start,
              mainAxisSize: MainAxisSize.min,
              children: [
                Text(label, style: theme.textTheme.labelSmall),
                SelectableText(
                  value,
                  style: theme.textTheme.bodyMedium?.copyWith(
                    fontFamily: PlatformFonts.mono,
                  ),
                ),
              ],
            ),
          ),
          IconButton(
            tooltip: 'Copy $label',
            constraints: const BoxConstraints(
              minWidth: PlatformSpacing.minTouchTarget,
              minHeight: PlatformSpacing.minTouchTarget,
            ),
            icon: const Icon(Icons.copy_outlined, size: 18),
            onPressed: () async {
              await onCopy(value);
              if (context.mounted) {
                PlatformSnackBar.show(context, copiedFeedback);
              }
            },
          ),
        ],
      ),
    );
  }
}
