import 'package:material_ui/material_ui.dart';

/// Centralized snackbar helper encapsulating all `showSnackBar` calls.
///
abstract final class PlatformSnackBar {
  /// Shows an accessible floating snackbar with [message].
  static void show(
    BuildContext context,
    String message, {
    bool isError = false,
    Duration duration = const Duration(seconds: 3),
    SnackBarAction? action,
  }) {
    final messenger = ScaffoldMessenger.maybeOf(context);
    if (messenger == null) return;
    final scheme = Theme.of(context).colorScheme;
    messenger
      ..hideCurrentSnackBar()
      ..showSnackBar(
        SnackBar(
          content: Text(
            message,
            style: isError ? TextStyle(color: scheme.onError) : null,
          ),
          backgroundColor: isError ? scheme.error : null,
          behavior: SnackBarBehavior.floating,
          duration: duration,
          action: action,
        ),
      );
  }
}
