import 'package:flutter/widgets.dart';

import 'breakpoints.dart';

/// Builds a widget tree receiving the resolved [WindowSizeClass] for its constraints.
///
class ResponsiveLayoutBuilder extends StatelessWidget {
  /// Creates a [ResponsiveLayoutBuilder].
  const ResponsiveLayoutBuilder({
    required this.builder,
    super.key,
  });

  /// Layout builder receiving the active [WindowSizeClass] and [BoxConstraints].
  final Widget Function(
    BuildContext context,
    WindowSizeClass sizeClass,
    BoxConstraints constraints,
  ) builder;

  @override
  Widget build(BuildContext context) => LayoutBuilder(
        builder: (context, constraints) => builder(
          context,
          Breakpoints.classify(
            constraints.maxWidth.isFinite
                ? constraints.maxWidth
                : MediaQuery.sizeOf(context).width,
          ),
          constraints,
        ),
      );
}
