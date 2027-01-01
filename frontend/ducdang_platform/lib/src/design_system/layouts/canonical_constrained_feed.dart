import 'package:material_ui/material_ui.dart';

/// Canonical centered feed layout constrained to a readable max width.
///
class CanonicalConstrainedFeed extends StatelessWidget {
  /// Creates a [CanonicalConstrainedFeed].
  const CanonicalConstrainedFeed({
    required this.children,
    this.maxWidth = 840,
    this.padding = const EdgeInsets.all(16),
    this.footer,
    super.key,
  });

  /// Scrollable body children.
  final List<Widget> children;

  /// Maximum content width on wide viewports.
  final double maxWidth;

  /// Inner padding around content.
  final EdgeInsetsGeometry padding;

  /// Optional persistent footer below feed content (e.g., legal footer).
  final Widget? footer;

  @override
  Widget build(BuildContext context) {
    return ListView(
      padding: padding,
      children: [
        Center(
          child: ConstrainedBox(
            constraints: BoxConstraints(maxWidth: maxWidth),
            child: Column(
              crossAxisAlignment: CrossAxisAlignment.stretch,
              children: children,
            ),
          ),
        ),
        if (footer != null) ...[
          const SizedBox(height: 24),
          footer!,
        ],
      ],
    );
  }
}
