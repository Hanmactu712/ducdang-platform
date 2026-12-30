import 'package:equatable/equatable.dart';
import 'package:flutter/material.dart';
import '../../../core.dart';

/// Immutable theme state managed by [ThemeCubit].
///
@immutable
class ThemeState extends Equatable {
  /// Creates a [ThemeState].
  const ThemeState({
    this.themeMode = ThemeMode.system,
    this.seedColor,
  });

  /// Active Material [ThemeMode].
  final ThemeMode themeMode;

  /// Optional user-selected accent override.
  final Color? seedColor;

  /// Returns a copy with updated fields.
  ThemeState copyWith({ThemeMode? themeMode, Color? seedColor}) => ThemeState(
        themeMode: themeMode ?? this.themeMode,
        seedColor: seedColor ?? this.seedColor,
      );

  @override
  List<Object?> get props => [themeMode, seedColor];
}

/// Cubit controlling light/dark/system theme mode and optional seed color.
///
class ThemeCubit extends SafeCubit<ThemeState> {
  /// Creates a [ThemeCubit].
  ThemeCubit({ThemeMode initialMode = ThemeMode.system})
      : super(ThemeState(themeMode: initialMode));

  /// Updates the active [ThemeMode].
  void setThemeMode(ThemeMode mode) =>
      safeEmit(state.copyWith(themeMode: mode));

  /// Updates the active brand seed color override.
  void setSeedColor(Color color) => safeEmit(state.copyWith(seedColor: color));
}
