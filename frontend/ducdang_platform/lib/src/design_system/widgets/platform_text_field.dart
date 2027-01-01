import 'package:material_ui/material_ui.dart';

import '../design/tokens.dart';

/// Accessible labeled text input field enforcing outlined Material 3 styling.
///
class PlatformTextField extends StatelessWidget {
  /// Creates a [PlatformTextField].
  const PlatformTextField({
    required this.label,
    this.controller,
    this.hintText,
    this.errorText,
    this.obscureText = false,
    this.keyboardType,
    this.textInputAction,
    this.onChanged,
    this.autofillHints,
    this.enabled = true,
    super.key,
  });

  /// Input label text.
  final String label;

  /// Optional controller.
  final TextEditingController? controller;

  /// Optional hint text.
  final String? hintText;

  /// Optional validation error message.
  final String? errorText;

  /// Whether input characters are obscured (passwords).
  final bool obscureText;

  /// Keyboard type hint.
  final TextInputType? keyboardType;

  /// Soft keyboard action button.
  final TextInputAction? textInputAction;

  /// Value change listener.
  final ValueChanged<String>? onChanged;

  /// Optional autofill hints.
  final Iterable<String>? autofillHints;

  /// Whether input is editable.
  final bool enabled;

  @override
  Widget build(BuildContext context) {
    return TextField(
      controller: controller,
      obscureText: obscureText,
      keyboardType: keyboardType,
      textInputAction: textInputAction,
      onChanged: onChanged,
      autofillHints: autofillHints,
      enabled: enabled,
      decoration: InputDecoration(
        labelText: label,
        hintText: hintText,
        errorText: errorText,
        border: OutlineInputBorder(
          borderRadius: BorderRadius.circular(PlatformRadii.sm),
        ),
      ),
    );
  }
}
