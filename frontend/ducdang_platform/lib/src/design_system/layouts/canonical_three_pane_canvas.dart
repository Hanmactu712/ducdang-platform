import 'package:material_ui/material_ui.dart';

import 'breakpoints.dart';
import 'responsive_layout_builder.dart';

/// Canonical three-pane canvas for workspaces and productivity shells.
///
class CanonicalThreePaneCanvas extends StatelessWidget {
  /// Creates a [CanonicalThreePaneCanvas].
  const CanonicalThreePaneCanvas({
    required this.centerPane,
    this.leftPane,
    this.rightPane,
    this.leftWidth = 280,
    this.rightWidth = 320,
    super.key,
  });

  /// Primary workspace pane.
  final Widget centerPane;

  /// Optional left navigation/history pane.
  final Widget? leftPane;

  /// Optional right inspector/context pane.
  final Widget? rightPane;

  /// Width of [leftPane] on expanded+ viewports.
  final double leftWidth;

  /// Width of [rightPane] on large+ viewports.
  final double rightWidth;

  @override
  Widget build(BuildContext context) {
    return ResponsiveLayoutBuilder(
      builder: (context, sizeClass, _) {
        final showLeft =
            leftPane != null &&
            (sizeClass == WindowSizeClass.expanded ||
                sizeClass == WindowSizeClass.large ||
                sizeClass == WindowSizeClass.extraLarge);
        final showRight =
            rightPane != null &&
            (sizeClass == WindowSizeClass.large ||
                sizeClass == WindowSizeClass.extraLarge);
        return Row(
          children: [
            if (showLeft) ...[
              SizedBox(width: leftWidth, child: leftPane),
              const VerticalDivider(width: 1),
            ],
            Expanded(child: centerPane),
            if (showRight) ...[
              const VerticalDivider(width: 1),
              SizedBox(width: rightWidth, child: rightPane),
            ],
          ],
        );
      },
    );
  }
}
