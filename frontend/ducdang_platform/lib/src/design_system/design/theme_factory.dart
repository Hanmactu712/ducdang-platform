import 'package:equatable/equatable.dart';
import 'package:flutter/material.dart';

import 'tokens.dart';

/// White-label brand configuration injected into [ThemeFactory] without forking.
///
@immutable
class BrandThemeConfig extends Equatable {
  /// Creates a [BrandThemeConfig].
  const BrandThemeConfig({
    required this.brandName,
    this.primaryColor = PlatformColors.primary,
    this.secondaryColor,
    this.fontFamilyUi = PlatformFonts.ui,
    this.fontFamilyMono = PlatformFonts.mono,
    this.logoBuilder,
    this.supportedLocales = const <Locale>[Locale('en'), Locale('vi')],
    this.customThemeExtensions = const <ThemeExtension<dynamic>>[],
  });

  /// Display brand name.
  final String brandName;

  /// Primary seed color.
  final Color primaryColor;

  /// Optional secondary accent color.
  final Color? secondaryColor;

  /// Primary UI font family name.
  final String fontFamilyUi;

  /// Monospace font family name for codes and tabular values.
  final String fontFamilyMono;

  /// Optional custom logo builder.
  final WidgetBuilder? logoBuilder;

  /// Locales supported by the host app (default `en`, `vi`).
  final List<Locale> supportedLocales;

  /// Additional host [ThemeExtension]s attached to generated [ThemeData].
  final List<ThemeExtension<dynamic>> customThemeExtensions;

  @override
  List<Object?> get props => [
        brandName,
        primaryColor,
        secondaryColor,
        fontFamilyUi,
        fontFamilyMono,
        supportedLocales,
      ];
}

/// Theme extension exposing white-label brand metadata to widgets.
///
@immutable
class PlatformBrandExtension extends ThemeExtension<PlatformBrandExtension> {
  /// Creates a [PlatformBrandExtension].
  const PlatformBrandExtension({
    required this.brandName,
    required this.fontFamilyMono,
    this.logoBuilder,
  });

  /// Host display brand name.
  final String brandName;

  /// Monospace font family name.
  final String fontFamilyMono;

  /// Optional logo builder.
  final WidgetBuilder? logoBuilder;

  @override
  PlatformBrandExtension copyWith({
    String? brandName,
    String? fontFamilyMono,
    WidgetBuilder? logoBuilder,
  }) =>
      PlatformBrandExtension(
        brandName: brandName ?? this.brandName,
        fontFamilyMono: fontFamilyMono ?? this.fontFamilyMono,
        logoBuilder: logoBuilder ?? this.logoBuilder,
      );

  @override
  PlatformBrandExtension lerp(
    ThemeExtension<PlatformBrandExtension>? other,
    double t,
  ) {
    if (other is! PlatformBrandExtension) return this;
    return t < 0.5 ? this : other;
  }
}

/// Material 3 [ThemeData] builder consuming [BrandThemeConfig].
///
abstract final class ThemeFactory {
  /// Builds a light Material 3 [ThemeData] configured with [brand].
  static ThemeData buildLight({
    BrandThemeConfig brand = const BrandThemeConfig(brandName: 'Platform'),
  }) =>
      _build(brand, Brightness.light);

  /// Builds a dark Material 3 [ThemeData] configured with [brand].
  static ThemeData buildDark({
    BrandThemeConfig brand = const BrandThemeConfig(brandName: 'Platform'),
  }) =>
      _build(brand, Brightness.dark);

  static ThemeData _build(BrandThemeConfig brand, Brightness brightness) {
    final isDark = brightness == Brightness.dark;
    final baseScheme = ColorScheme.fromSeed(
      seedColor: brand.primaryColor,
      secondary: brand.secondaryColor,
      brightness: brightness,
    );
    final base = ThemeData(
      useMaterial3: true,
      brightness: brightness,
      colorScheme: baseScheme,
      fontFamily: brand.fontFamilyUi,
      scaffoldBackgroundColor: isDark
          ? PlatformColors.darkBackground
          : PlatformColors.lightBackground,
    );
    final semantic =
        isDark ? PlatformSemanticColors.dark : PlatformSemanticColors.light;
    final brandExt = PlatformBrandExtension(
      brandName: brand.brandName,
      fontFamilyMono: brand.fontFamilyMono,
      logoBuilder: brand.logoBuilder,
    );
    final theme = ThemeData(
      useMaterial3: true,
      brightness: brightness,
      colorScheme: baseScheme,
      fontFamily: brand.fontFamilyUi,
      scaffoldBackgroundColor: isDark
          ? PlatformColors.darkBackground
          : PlatformColors.lightBackground,
      textTheme: base.textTheme.apply(fontFamily: brand.fontFamilyUi),
      cardTheme: CardThemeData(
        color:
            isDark ? PlatformColors.darkSurface : PlatformColors.lightSurface,
        elevation: 0,
        shape: RoundedRectangleBorder(
          borderRadius: BorderRadius.circular(PlatformRadii.md),
          side: BorderSide(
            color:
                isDark ? PlatformColors.darkBorder : PlatformColors.lightBorder,
          ),
        ),
      ),
      extensions: [semantic, brandExt],
    );
    if (brand.customThemeExtensions.isEmpty) {
      return theme;
    }
    return theme.copyWith(
      extensions: [
        ...theme.extensions.values,
        ...brand.customThemeExtensions,
      ].cast(),
    );
  }
}
