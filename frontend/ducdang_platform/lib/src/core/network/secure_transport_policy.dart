import 'package:flutter/foundation.dart' show kDebugMode;

/// Thrown when an endpoint URL violates transport security requirements.
///
class SecureTransportConfigurationException implements Exception {
  /// Creates a [SecureTransportConfigurationException].
  const SecureTransportConfigurationException(this.message);

  /// Safe diagnostic message identifying the misconfigured endpoint field.
  final String message;

  @override
  String toString() => 'SecureTransportConfigurationException: $message';
}

/// Enforces `https`/`wss` transport for all non-debug and non-loopback endpoints.
///
abstract final class SecureTransportPolicy {
  /// Permitted cleartext loopback hosts strictly in local debug builds.
  static const Set<String> debugLoopbackHosts = <String>{
    'localhost',
    '127.0.0.1',
    '::1',
    '10.0.2.2',
    '10.0.3.2',
  };

  /// Effective debug flag combining [kDebugMode] with `APP_ENV == 'debug'`.
  static bool get defaultIsDebugBuild =>
      kDebugMode &&
      const String.fromEnvironment('APP_ENV', defaultValue: 'debug') == 'debug';

  /// Validates [rawUrl], returning the normalized URL string or throwing
  /// [SecureTransportConfigurationException] if insecure or malformed.
  static String validateUrl(
    String rawUrl, {
    required String name,
    bool? isDebugBuild,
    bool allowWebSocket = true,
  }) {
    final effectiveDebug = isDebugBuild ?? defaultIsDebugBuild;
    final trimmed = rawUrl.trim();
    final uri = Uri.tryParse(trimmed);
    if (uri == null || !uri.hasScheme || uri.host.isEmpty) {
      throw SecureTransportConfigurationException(
        'Endpoint "$name" is not a valid absolute URL.',
      );
    }

    final scheme = uri.scheme.toLowerCase();
    final isSecureScheme =
        scheme == 'https' || (allowWebSocket && scheme == 'wss');
    if (isSecureScheme) {
      return trimmed.endsWith('/')
          ? trimmed.replaceAll(RegExp(r'/+$'), '')
          : trimmed;
    }

    final isLoopbackHttp =
        scheme == 'http' || (allowWebSocket && scheme == 'ws');
    if (effectiveDebug &&
        isLoopbackHttp &&
        debugLoopbackHosts.contains(uri.host.toLowerCase())) {
      return trimmed.endsWith('/')
          ? trimmed.replaceAll(RegExp(r'/+$'), '')
          : trimmed;
    }

    throw SecureTransportConfigurationException(
      'Endpoint "$name" must use HTTPS${allowWebSocket ? "/WSS" : ""} '
      '(cleartext "$scheme://" is prohibited outside debug loopback hosts).',
    );
  }
}
