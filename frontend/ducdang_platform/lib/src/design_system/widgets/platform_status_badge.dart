import 'package:flutter/material.dart';

import '../design/tokens.dart';

/// Compact semantic status pill badge.
///
class PlatformStatusBadge extends StatelessWidget {
  /// Creates a [PlatformStatusBadge].
  const PlatformStatusBadge({
    required this.label,
    required this.color,
    super.key,
  });

  /// Short uppercase or title-case status text.
  final String label;

  /// Semantic accent color.
  final Color color;

  @override
  Widget build(BuildContext context) {
    return Container(
      padding: const EdgeInsets.symmetric(
        horizontal: PlatformSpacing.sm,
        vertical: PlatformSpacing.xs,
      ),
      decoration: BoxDecoration(
        color: color.withValues(alpha: 0.14),
        borderRadius: BorderRadius.circular(PlatformRadii.pill),
        border: Border.all(color: color.withValues(alpha: 0.35)),
      ),
      child: Text(
        label,
        style: Theme.of(context)
            .textTheme
            .labelSmall
            ?.copyWith(color: color, fontWeight: FontWeight.w600),
      ),
    );
  }
}
