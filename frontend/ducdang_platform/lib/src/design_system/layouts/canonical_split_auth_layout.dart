import 'package:material_ui/material_ui.dart';

import 'breakpoints.dart';
import 'responsive_layout_builder.dart';

/// Canonical split authentication layout placing optional hero branding beside
/// the auth form card on expanded+ viewports.
///
class CanonicalSplitAuthLayout extends StatelessWidget {
  /// Creates a [CanonicalSplitAuthLayout].
  const CanonicalSplitAuthLayout({
    required this.form,
    this.brandPanel,
    this.footer,
    super.key,
  });

  /// Auth form widget.
  final Widget form;

  /// Optional visual/branding side panel shown on expanded+ viewports.
  final Widget? brandPanel;

  /// Optional footer below the auth card (e.g., legal footer).
  final Widget? footer;

  @override
  Widget build(BuildContext context) {
    return ResponsiveLayoutBuilder(
      builder: (context, sizeClass, _) {
        final showSplit =
            brandPanel != null &&
            (sizeClass == WindowSizeClass.expanded ||
                sizeClass == WindowSizeClass.large ||
                sizeClass == WindowSizeClass.extraLarge);

        final formScroll = SingleChildScrollView(
          padding: const EdgeInsets.all(24),
          child: Center(
            child: ConstrainedBox(
              constraints: const BoxConstraints(maxWidth: 440),
              child: Column(
                mainAxisSize: MainAxisSize.min,
                crossAxisAlignment: CrossAxisAlignment.stretch,
                children: [
                  form,
                  if (footer != null) ...[
                    const SizedBox(height: 24),
                    footer!,
                  ],
                ],
              ),
            ),
          ),
        );

        if (!showSplit) return formScroll;
        return Row(
          children: [
            Expanded(child: brandPanel!),
            const VerticalDivider(width: 1),
            Expanded(child: formScroll),
          ],
        );
      },
    );
  }
}
