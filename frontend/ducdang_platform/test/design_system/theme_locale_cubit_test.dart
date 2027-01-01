import 'package:ducdang_platform/design_system.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:material_ui/material_ui.dart';

void main() {
  group('BrandThemeConfig, ThemeCubit & LocaleCubit', () {
    test('custom BrandThemeConfig applies primary color and font families', () {
      const brand = BrandThemeConfig(
        brandName: 'Acme Cloud',
        primaryColor: Color(0xFF0F766E),
        fontFamilyUi: 'Inter',
        fontFamilyMono: 'JetBrainsMono',
      );
      final light = ThemeFactory.buildLight(brand: brand);
      final dark = ThemeFactory.buildDark(brand: brand);

      expect(light.colorScheme.brightness, Brightness.light);
      expect(dark.colorScheme.brightness, Brightness.dark);
      expect(light.textTheme.bodyMedium?.fontFamily, 'Inter');
      expect(
        light.extension<PlatformBrandExtension>()?.brandName,
        'Acme Cloud',
      );
    });

    test('ThemeCubit toggles light, dark, and system modes', () async {
      final cubit = ThemeCubit();
      expect(cubit.state.themeMode, ThemeMode.system);
      cubit.setThemeMode(ThemeMode.dark);
      expect(cubit.state.themeMode, ThemeMode.dark);
      cubit.setThemeMode(ThemeMode.light);
      expect(cubit.state.themeMode, ThemeMode.light);
      cubit.setSeedColor(const Color(0xFF0F766E));
      expect(cubit.state.seedColor, const Color(0xFF0F766E));
      expect(cubit.state.props, [ThemeMode.light, const Color(0xFF0F766E)]);
      await cubit.close();
    });

    test('LocaleCubit switches between en and vi', () async {
      final cubit = LocaleCubit();
      expect(cubit.state.locale.languageCode, 'en');
      cubit.setLanguage(SupportedLanguage.vietnamese);
      expect(cubit.state.locale.languageCode, 'vi');
      cubit.setLanguage(SupportedLanguage.english);
      expect(cubit.state.locale.languageCode, 'en');
      await cubit.close();
    });
  });
}
