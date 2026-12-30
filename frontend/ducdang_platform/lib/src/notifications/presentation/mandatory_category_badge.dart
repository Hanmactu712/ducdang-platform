import 'package:flutter/material.dart';

/// Badge indicating a notification category is mandatory and cannot be muted.
///
class MandatoryCategoryBadge extends StatelessWidget {
  /// Creates a [MandatoryCategoryBadge].
  const MandatoryCategoryBadge({
    this.label = 'Required',
    super.key,
  });

  /// Short localized badge label.
  final String label;

  @override
  Widget build(BuildContext context) {
    final scheme = Theme.of(context).colorScheme;
    return Semantics(
      label: label,
      child: Container(
        padding: const EdgeInsets.symmetric(horizontal: 8, vertical: 2),
        decoration: BoxDecoration(
          color: scheme.secondaryContainer,
          borderRadius: BorderRadius.circular(12),
        ),
        child: Text(
          label,
          style: Theme.of(context).textTheme.labelSmall?.copyWith(
                color: scheme.onSecondaryContainer,
              ),
        ),
      ),
    );
  }
}
