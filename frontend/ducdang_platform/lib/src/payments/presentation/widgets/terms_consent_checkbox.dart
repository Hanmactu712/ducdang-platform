import 'package:material_ui/material_ui.dart';

/// Explicit, un-prechecked MoIT terms & policies consent checkbox required
/// before order submission.
///
class TermsConsentCheckbox extends StatelessWidget {
  /// Creates a [TermsConsentCheckbox].
  const TermsConsentCheckbox({
    required this.value,
    required this.onChanged,
    this.label =
        'I agree to the General Terms, Payment, Delivery, and Refund policies.',
    super.key,
  });

  /// Whether the user has explicitly checked consent.
  final bool value;

  /// Callback updating consent state.
  final ValueChanged<bool> onChanged;

  /// Accessible consent label text.
  final String label;

  @override
  Widget build(BuildContext context) {
    return CheckboxListTile(
      value: value,
      controlAffinity: ListTileControlAffinity.leading,
      contentPadding: EdgeInsets.zero,
      title: Text(label),
      onChanged: (next) => onChanged(next ?? false),
    );
  }
}
