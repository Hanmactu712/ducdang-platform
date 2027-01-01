import 'package:equatable/equatable.dart';
import 'package:material_ui/material_ui.dart';

import '../../../core.dart';

/// Built-in supported languages for `ducdang_platform/design_system.dart`.
///
enum SupportedLanguage {
  /// English (`en`).
  english('en', 'English'),

  /// Vietnamese (`vi`).
  vietnamese('vi', 'Tiếng Việt');

  const SupportedLanguage(this.languageCode, this.nativeLabel);

  /// ISO 639-1 language code.
  final String languageCode;

  /// Native display name.
  final String nativeLabel;

  /// Corresponding Flutter [Locale].
  Locale get locale => Locale(languageCode);
}

/// Immutable locale state managed by [LocaleCubit].
///
@immutable
class LocaleState extends Equatable {
  /// Creates a [LocaleState].
  const LocaleState({this.language = SupportedLanguage.english});

  /// Active language.
  final SupportedLanguage language;

  /// Active Flutter [Locale].
  Locale get locale => language.locale;

  @override
  List<Object?> get props => [language];
}

/// Cubit controlling the active UI locale (`en` ↔ `vi`).
///
class LocaleCubit extends SafeCubit<LocaleState> {
  /// Creates a [LocaleCubit].
  LocaleCubit({SupportedLanguage initialLanguage = SupportedLanguage.english})
    : super(LocaleState(language: initialLanguage));

  /// Updates the active UI language.
  void setLanguage(SupportedLanguage language) =>
      safeEmit(LocaleState(language: language));
}
