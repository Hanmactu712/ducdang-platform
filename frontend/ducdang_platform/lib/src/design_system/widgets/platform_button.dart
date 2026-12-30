import 'package:flutter/material.dart';

import '../design/tokens.dart';

/// Visual emphasis variants for [PlatformButton].
enum PlatformButtonVariant {
  /// High-emphasis filled primary button.
  primary,

  /// Medium-emphasis tonal/outlined secondary button.
  secondary,

  /// Low-emphasis text button.
  text,

  /// Destructive danger action button.
  danger,
}

/// Accessible WCAG 2.1 AA button enforcing `>=48dp` minimum touch target.
///
class PlatformButton extends StatelessWidget {
  /// Creates a [PlatformButton].
  const PlatformButton({
    required this.label,
    required this.onPressed,
    this.variant = PlatformButtonVariant.primary,
    this.icon,
    this.isLoading = false,
    this.semanticsLabel,
    this.expand = false,
    super.key,
  });

  /// Visible button label.
  final String label;

  /// Tap callback; `null` disables the button.
  final VoidCallback? onPressed;

  /// Visual style variant.
  final PlatformButtonVariant variant;

  /// Optional leading icon.
  final IconData? icon;

  /// Displays a compact spinner and disables taps while `true`.
  final bool isLoading;

  /// Optional override for screen-reader semantics label.
  final String? semanticsLabel;

  /// Expands horizontally to fill available width.
  final bool expand;

  @override
  Widget build(BuildContext context) {
    final scheme = Theme.of(context).colorScheme;
    final effectiveOnPressed = isLoading ? null : onPressed;
    final child = isLoading
        ? const SizedBox(
            width: 18,
            height: 18,
            child: CircularProgressIndicator(strokeWidth: 2),
          )
        : Row(
            mainAxisSize: expand ? MainAxisSize.max : MainAxisSize.min,
            mainAxisAlignment: MainAxisAlignment.center,
            children: [
              if (icon != null) ...[
                Icon(icon, size: 18),
                const SizedBox(width: 8),
              ],
              Flexible(child: Text(label, textAlign: TextAlign.center)),
            ],
          );

    const minSize =
        Size(PlatformSpacing.minTouchTarget, PlatformSpacing.minTouchTarget);
    final Widget button = switch (variant) {
      PlatformButtonVariant.primary => FilledButton(
          style: FilledButton.styleFrom(minimumSize: minSize),
          onPressed: effectiveOnPressed,
          child: child,
        ),
      PlatformButtonVariant.secondary => OutlinedButton(
          style: OutlinedButton.styleFrom(minimumSize: minSize),
          onPressed: effectiveOnPressed,
          child: child,
        ),
      PlatformButtonVariant.text => TextButton(
          style: TextButton.styleFrom(minimumSize: minSize),
          onPressed: effectiveOnPressed,
          child: child,
        ),
      PlatformButtonVariant.danger => FilledButton(
          style: FilledButton.styleFrom(
            minimumSize: minSize,
            backgroundColor: scheme.error,
            foregroundColor: scheme.onError,
          ),
          onPressed: effectiveOnPressed,
          child: child,
        ),
    };

    return Semantics(
      button: true,
      enabled: effectiveOnPressed != null,
      label: semanticsLabel ?? label,
      child: expand ? SizedBox(width: double.infinity, child: button) : button,
    );
  }
}
