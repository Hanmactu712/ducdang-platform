import 'package:material_ui/material_ui.dart';

/// Compact drawer/rail legal entry displayed on focused workspace routes
/// (`isFocusedWorkspaceRoute == true`).
///
class MoitCompactLegalEntry extends StatelessWidget {
  /// Creates a [MoitCompactLegalEntry].
  const MoitCompactLegalEntry({
    required this.onTap,
    this.label = 'Legal & Info',
    super.key,
  });

  /// Navigation callback opening `/legal`.
  final VoidCallback onTap;

  /// Accessible compact label.
  final String label;

  @override
  Widget build(BuildContext context) {
    return TextButton.icon(
      onPressed: onTap,
      icon: const Icon(Icons.gavel_outlined, size: 18),
      label: Text(label),
    );
  }
}
