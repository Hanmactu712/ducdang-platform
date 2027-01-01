import 'package:material_ui/material_ui.dart';

import 'breakpoints.dart';
import 'responsive_layout_builder.dart';

/// Canonical list-detail layout collapsing to single pane on compact/medium.
///
class CanonicalListDetailLayout extends StatelessWidget {
  /// Creates a [CanonicalListDetailLayout].
  const CanonicalListDetailLayout({
    required this.listPane,
    this.detailPane,
    this.emptyDetail,
    this.listWidth = 360,
    super.key,
  });

  /// Primary list widget.
  final Widget listPane;

  /// Selected detail widget, if any.
  final Widget? detailPane;

  /// Placeholder shown in the detail slot on wide screens when nothing is selected.
  final Widget? emptyDetail;

  /// Fixed width allocated to [listPane] in two-pane mode.
  final double listWidth;

  @override
  Widget build(BuildContext context) {
    return ResponsiveLayoutBuilder(
      builder: (context, sizeClass, _) {
        final twoPane =
            sizeClass == WindowSizeClass.expanded ||
            sizeClass == WindowSizeClass.large ||
            sizeClass == WindowSizeClass.extraLarge;
        if (!twoPane) {
          return detailPane ?? listPane;
        }
        return Row(
          children: [
            SizedBox(width: listWidth, child: listPane),
            const VerticalDivider(width: 1),
            Expanded(
              child: detailPane ?? emptyDetail ?? const SizedBox.shrink(),
            ),
          ],
        );
      },
    );
  }
}
