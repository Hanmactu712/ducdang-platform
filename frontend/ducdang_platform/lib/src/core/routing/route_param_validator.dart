/// Strict input validation rules for dynamic route path & query parameters.
///
abstract final class RouteParamValidator {
  /// Strict allow-list pattern for safe identifiers (max 64 chars).
  static final RegExp safeIdPattern = RegExp(r'^[A-Za-z0-9_-]{1,64}$');

  /// Returns the trimmed identifier if it matches [safeIdPattern], or `null`.
  static String? validateSafeId(String? raw) {
    if (raw == null) return null;
    final trimmed = raw.trim();
    if (trimmed.isEmpty || !safeIdPattern.hasMatch(trimmed)) {
      return null;
    }
    return trimmed;
  }

  /// Validates an optional safe identifier.
  static String? validateOptionalSafeId(String? raw) => validateSafeId(raw);
}
