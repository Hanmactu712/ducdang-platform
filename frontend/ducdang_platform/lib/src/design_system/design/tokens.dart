import 'package:flutter/material.dart';

/// Base neutral and accent color tokens for `ducdang_platform/design_system.dart`.
///
abstract final class PlatformColors {
  /// Default brand primary accent (Indigo-Teal neutral).
  static const Color primary = Color(0xFF1D4ED8);

  /// Default secondary accent.
  static const Color secondary = Color(0xFF0F766E);

  /// Light background surface.
  static const Color lightBackground = Color(0xFFF8FAFC);

  /// Dark background surface.
  static const Color darkBackground = Color(0xFF0B1120);

  /// Light card surface.
  static const Color lightSurface = Color(0xFFFFFFFF);

  /// Dark card surface.
  static const Color darkSurface = Color(0xFF111827);

  /// Light border hairline.
  static const Color lightBorder = Color(0xFFE2E8F0);

  /// Dark border hairline.
  static const Color darkBorder = Color(0xFF1E293B);
}

/// Semantic status color extension supporting light and dark themes.
///
@immutable
class PlatformSemanticColors extends ThemeExtension<PlatformSemanticColors> {
  /// Creates a [PlatformSemanticColors] theme extension.
  const PlatformSemanticColors({
    required this.success,
    required this.warning,
    required this.danger,
    required this.info,
  });

  /// Default high-contrast light semantic palette.
  static const PlatformSemanticColors light = PlatformSemanticColors(
    success: Color(0xFF15803D),
    warning: Color(0xFFB45309),
    danger: Color(0xFFB91C1C),
    info: Color(0xFF1D4ED8),
  );

  /// Default high-contrast dark semantic palette.
  static const PlatformSemanticColors dark = PlatformSemanticColors(
    success: Color(0xFF4ADE80),
    warning: Color(0xFFFBBF24),
    danger: Color(0xFFF87171),
    info: Color(0xFF60A5FA),
  );

  /// Success state color.
  final Color success;

  /// Warning state color.
  final Color warning;

  /// Danger / error state color.
  final Color danger;

  /// Informational state color.
  final Color info;

  @override
  PlatformSemanticColors copyWith({
    Color? success,
    Color? warning,
    Color? danger,
    Color? info,
  }) =>
      PlatformSemanticColors(
        success: success ?? this.success,
        warning: warning ?? this.warning,
        danger: danger ?? this.danger,
        info: info ?? this.info,
      );

  @override
  PlatformSemanticColors lerp(
    ThemeExtension<PlatformSemanticColors>? other,
    double t,
  ) {
    if (other is! PlatformSemanticColors) return this;
    return PlatformSemanticColors(
      success: Color.lerp(success, other.success, t)!,
      warning: Color.lerp(warning, other.warning, t)!,
      danger: Color.lerp(danger, other.danger, t)!,
      info: Color.lerp(info, other.info, t)!,
    );
  }
}

/// Spacing scale tokens (4dp grid).
///
abstract final class PlatformSpacing {
  /// 4dp spacing.
  static const double xs = 4;

  /// 8dp spacing.
  static const double sm = 8;

  /// 12dp spacing.
  static const double md = 12;

  /// 16dp spacing.
  static const double lg = 16;

  /// 24dp spacing.
  static const double xl = 24;

  /// 32dp spacing.
  static const double xxl = 32;

  /// Minimum interactive touch target size (WCAG 2.1 AA / Material 3).
  static const double minTouchTarget = 48;
}

/// Corner radius tokens.
///
abstract final class PlatformRadii {
  /// 8dp small radius.
  static const double sm = 8;

  /// 12dp medium radius.
  static const double md = 12;

  /// 16dp large radius.
  static const double lg = 16;

  /// Full pill radius.
  static const double pill = 999;
}

/// Motion duration and curve tokens honoring reduced-motion preferences.
///
abstract final class MotionTokens {
  /// Fast feedback transition (`120ms`).
  static const Duration fast = Duration(milliseconds: 120);

  /// Standard layout/control transition (`220ms`).
  static const Duration standard = Duration(milliseconds: 220);

  /// Emphasized entrance transition (`320ms`).
  static const Duration emphasized = Duration(milliseconds: 320);

  /// Standard easing curve.
  static const Curve standardCurve = Curves.easeInOutCubic;

  /// Resolves [base] or [Duration.zero] when reduced motion is enabled.
  static Duration resolve(BuildContext context, Duration base) =>
      MediaQuery.disableAnimationsOf(context) ? Duration.zero : base;
}

/// Default font family constants.
///
abstract final class PlatformFonts {
  /// Default UI font family (system fallback when custom font unavailable).
  static const String ui = 'Roboto';

  /// Default monospace font family.
  static const String mono = 'monospace';
}
