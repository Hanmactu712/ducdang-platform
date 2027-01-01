import 'package:material_ui/material_ui.dart';

import '../design/tokens.dart';

/// Standard bordered surface card honoring theme tokens.
///
class PlatformCard extends StatelessWidget {
  /// Creates a [PlatformCard].
  const PlatformCard({
    required this.child,
    this.padding = const EdgeInsets.all(PlatformSpacing.lg),
    this.onTap,
    super.key,
  });

  /// Card body content.
  final Widget child;

  /// Inner padding.
  final EdgeInsetsGeometry padding;

  /// Optional tap callback making the card interactive.
  final VoidCallback? onTap;

  @override
  Widget build(BuildContext context) {
    final content = Padding(padding: padding, child: child);
    return Card(
      clipBehavior: Clip.antiAlias,
      child: onTap != null ? InkWell(onTap: onTap, child: content) : content,
    );
  }
}
