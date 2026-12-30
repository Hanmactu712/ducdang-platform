import 'route_param_validator.dart';

/// Enforces strict open-redirect, traversal, control-character, and allow-list
/// validation on post-auth / deep-link redirect targets.
///
class RedirectSafetyPolicy {
  /// Creates a [RedirectSafetyPolicy].
  const RedirectSafetyPolicy({
    required this.allowedExactPaths,
    required this.defaultDestination,
    this.allowedPrefixes = const <String>[],
    this.disallowedPaths = const <String>{},
    this.allowedQueryKeys,
  });

  /// Exact relative paths permitted by the host shell.
  final Set<String> allowedExactPaths;

  /// Dynamic path prefixes permitted when trailing segments pass [RouteParamValidator.validateSafeId].
  final List<String> allowedPrefixes;

  /// Explicit relative paths disallowed as redirect destinations (e.g. `'/login'`).
  final Set<String> disallowedPaths;

  /// Optional allow-list of query parameter keys.
  final Set<String>? allowedQueryKeys;

  /// Safe fallback route returned by [resolveOrDefault] when validation fails.
  final String defaultDestination;

  static final RegExp _controlCharPattern = RegExp(r'[\x00-\x1F\x7F]');
  static final RegExp _nestedSchemePattern = RegExp(
    '(?:[A-Za-z][A-Za-z0-9+.-]*:)',
    caseSensitive: false,
  );

  /// Returns a sanitized relative route URI string or `null` if [rawTarget] fails validation.
  String? sanitize(String? rawTarget) {
    if (rawTarget == null) return null;
    final trimmed = rawTarget.trim();
    if (trimmed.isEmpty ||
        trimmed.contains(r'\') ||
        _controlCharPattern.hasMatch(trimmed) ||
        !trimmed.startsWith('/') ||
        trimmed.startsWith('//')) {
      return null;
    }

    var decoded = trimmed;
    for (var i = 0; i < 3; i++) {
      try {
        final next = Uri.decodeComponent(decoded);
        if (next == decoded) break;
        decoded = next;
      } on FormatException {
        return null;
      }
    }
    try {
      if (Uri.decodeComponent(decoded) != decoded) return null;
    } on FormatException {
      return null;
    }

    if (decoded.contains(r'\') ||
        _controlCharPattern.hasMatch(decoded) ||
        !decoded.startsWith('/') ||
        decoded.startsWith('//')) {
      return null;
    }

    final rawUri = Uri.tryParse(trimmed);
    final decodedUri = Uri.tryParse(decoded);
    if (rawUri == null || decodedUri == null) return null;
    if (rawUri.hasScheme ||
        rawUri.hasAuthority ||
        rawUri.userInfo.isNotEmpty ||
        decodedUri.hasScheme ||
        decodedUri.hasAuthority ||
        decodedUri.userInfo.isNotEmpty) {
      return null;
    }
    if (rawUri.pathSegments.any((s) => s == '.' || s == '..') ||
        decodedUri.pathSegments.any((s) => s == '.' || s == '..')) {
      return null;
    }

    var path = decodedUri.path;
    if (path.length > 1 && path.endsWith('/')) {
      path = path.substring(0, path.length - 1);
    }
    if (!path.startsWith('/') || path.startsWith('//')) return null;
    if (disallowedPaths.contains(path)) return null;

    var allowed = allowedExactPaths.contains(path);
    if (!allowed) {
      for (final prefix in allowedPrefixes) {
        if (path.startsWith(prefix)) {
          final remainder = path.substring(prefix.length);
          if (remainder.isNotEmpty) {
            final segments = remainder.split('/');
            if (segments.isNotEmpty &&
                segments.every(
                  (s) => RouteParamValidator.validateSafeId(s) != null,
                )) {
              allowed = true;
              break;
            }
          }
        }
      }
    }
    if (!allowed) return null;
    if (!rawUri.hasQuery) return path;

    final sanitizedQuery = <String, String>{};
    for (final entry in rawUri.queryParameters.entries) {
      if (allowedQueryKeys != null && !allowedQueryKeys!.contains(entry.key)) {
        return null;
      }
      if (_isUnsafeQueryComponent(entry.key) ||
          _isUnsafeQueryComponent(entry.value)) {
        return null;
      }
      sanitizedQuery[entry.key] = entry.value;
    }

    return Uri(
      path: path,
      queryParameters: sanitizedQuery.isEmpty ? null : sanitizedQuery,
    ).toString();
  }

  /// Returns sanitized [rawTarget] or falls back to [defaultDestination].
  String resolveOrDefault(String? rawTarget) =>
      sanitize(rawTarget) ?? defaultDestination;

  static bool _isUnsafeQueryComponent(String component) {
    if (component.contains(r'\') || _controlCharPattern.hasMatch(component)) {
      return true;
    }
    if (_nestedSchemePattern.hasMatch(component) || component.contains('//')) {
      return true;
    }
    return false;
  }
}
