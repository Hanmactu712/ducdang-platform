import 'package:flutter/material.dart';

import '../design/tokens.dart';

/// Semantic severity tone for [PlatformBanner].
enum PlatformBannerTone {
  /// Informational notice.
  info,

  /// Success confirmation.
  success,

  /// Caution / warning notice.
  warning,

  /// Error / blocking notice.
  danger,
}

/// Inline semantic alert banner.
///
class PlatformBanner extends StatelessWidget {
  /// Creates a [PlatformBanner].
  const PlatformBanner({
    required this.message,
    this.title,
    this.tone = PlatformBannerTone.info,
    this.action,
    super.key,
  });

  /// Optional short heading.
  final String? title;

  /// Banner body message.
  final String message;

  /// Semantic tone.
  final PlatformBannerTone tone;

  /// Optional trailing action widget.
  final Widget? action;

  @override
  Widget build(BuildContext context) {
    final semantic = Theme.of(context).extension<PlatformSemanticColors>() ??
        PlatformSemanticColors.light;
    final (Color accent, IconData icon) = switch (tone) {
      PlatformBannerTone.info => (semantic.info, Icons.info_outline),
      PlatformBannerTone.success => (
          semantic.success,
          Icons.check_circle_outline
        ),
      PlatformBannerTone.warning => (semantic.warning, Icons.warning_amber),
      PlatformBannerTone.danger => (semantic.danger, Icons.error_outline),
    };

    return Semantics(
      liveRegion: true,
      child: Container(
        padding: const EdgeInsets.all(PlatformSpacing.md),
        decoration: BoxDecoration(
          color: accent.withValues(alpha: 0.1),
          borderRadius: BorderRadius.circular(PlatformRadii.sm),
          border: Border.all(color: accent.withValues(alpha: 0.35)),
        ),
        child: Row(
          crossAxisAlignment: CrossAxisAlignment.start,
          children: [
            Icon(icon, color: accent, size: 20),
            const SizedBox(width: PlatformSpacing.sm),
            Expanded(
              child: Column(
                crossAxisAlignment: CrossAxisAlignment.start,
                mainAxisSize: MainAxisSize.min,
                children: [
                  if (title != null)
                    Text(
                      title!,
                      style: Theme.of(context)
                          .textTheme
                          .labelLarge
                          ?.copyWith(color: accent),
                    ),
                  Text(message, style: Theme.of(context).textTheme.bodyMedium),
                ],
              ),
            ),
            if (action != null) ...[
              const SizedBox(width: PlatformSpacing.sm),
              action!,
            ],
          ],
        ),
      ),
    );
  }
}
