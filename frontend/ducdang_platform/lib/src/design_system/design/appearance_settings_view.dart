import 'package:flutter_bloc/flutter_bloc.dart';
import 'package:material_ui/material_ui.dart';

import 'locale_cubit.dart';
import 'settings_section.dart';
import 'theme_cubit.dart';

/// Turnkey appearance & language settings view bound to [ThemeCubit] and [LocaleCubit].
///
class AppearanceSettingsView extends StatelessWidget {
  /// Creates an [AppearanceSettingsView].
  const AppearanceSettingsView({
    this.appearanceTitle = 'Appearance',
    this.languageTitle = 'Language',
    super.key,
  });

  /// Heading for the theme mode section.
  final String appearanceTitle;

  /// Heading for the language picker section.
  final String languageTitle;

  @override
  Widget build(BuildContext context) {
    return ListView(
      padding: const EdgeInsets.all(16),
      children: [
        BlocBuilder<ThemeCubit, ThemeState>(
          builder: (context, state) => SettingsSection(
            title: appearanceTitle,
            children: [
              SegmentedButton<ThemeMode>(
                segments: const [
                  ButtonSegment(value: ThemeMode.system, label: Text('System')),
                  ButtonSegment(value: ThemeMode.light, label: Text('Light')),
                  ButtonSegment(value: ThemeMode.dark, label: Text('Dark')),
                ],
                selected: {state.themeMode},
                onSelectionChanged: (selection) =>
                    context.read<ThemeCubit>().setThemeMode(selection.first),
              ),
            ],
          ),
        ),
        BlocBuilder<LocaleCubit, LocaleState>(
          builder: (context, state) => SettingsSection(
            title: languageTitle,
            children: [
              SegmentedButton<SupportedLanguage>(
                segments: SupportedLanguage.values
                    .map(
                      (lang) => ButtonSegment(
                        value: lang,
                        label: Text(lang.nativeLabel),
                      ),
                    )
                    .toList(growable: false),
                selected: {state.language},
                onSelectionChanged: (selection) =>
                    context.read<LocaleCubit>().setLanguage(selection.first),
              ),
            ],
          ),
        ),
      ],
    );
  }
}
