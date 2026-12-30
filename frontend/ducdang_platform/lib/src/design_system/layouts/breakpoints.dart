import 'package:flutter/widgets.dart';

/// Canonical 5-tier adaptive window size classes.
///
enum WindowSizeClass {
  /// `0–599dp` (phones).
  compact,

  /// `600–839dp` (small tablets / foldables).
  medium,

  /// `840–1199dp` (tablets / small laptops).
  expanded,

  /// `1200–1599dp` (desktop).
  large,

  /// `>=1600dp` (wide desktop).
  extraLarge,
}

/// Breakpoint classifier matching Material 3 / Feature `061` 5-tier grid.
///
abstract final class Breakpoints {
  /// Lower bound for [WindowSizeClass.medium].
  static const double medium = 600;

  /// Lower bound for [WindowSizeClass.expanded].
  static const double expanded = 840;

  /// Lower bound for [WindowSizeClass.large].
  static const double large = 1200;

  /// Lower bound for [WindowSizeClass.extraLarge].
  static const double extraLarge = 1600;

  /// Classifies [width] into its [WindowSizeClass].
  static WindowSizeClass classify(double width) {
    if (width >= extraLarge) return WindowSizeClass.extraLarge;
    if (width >= large) return WindowSizeClass.large;
    if (width >= expanded) return WindowSizeClass.expanded;
    if (width >= medium) return WindowSizeClass.medium;
    return WindowSizeClass.compact;
  }

  /// Resolves the [WindowSizeClass] from [MediaQuery.sizeOf].
  static WindowSizeClass of(BuildContext context) =>
      classify(MediaQuery.sizeOf(context).width);
}
