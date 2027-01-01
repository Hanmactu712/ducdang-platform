/// Redacts personally identifiable information and secrets from text and maps.
///
abstract final class PiiSanitizer {
  static const String _redacted = '***REDACTED***';

  static const Set<String> _sensitiveKeys = <String>{
    'password',
    'passwd',
    'token',
    'authorization',
    'jwt',
    'refresh_token',
    'access_token',
    'id_token',
    'secret',
    'client_secret',
    'api_secret',
    'webhook_secret',
    'signing_key',
    'service_role_key',
    'private_key',
    'api_key',
    'otp',
    'totp',
    'code',
    'pin',
  };

  static final RegExp _bearerRegex = RegExp(
    r'Bearer\s+[A-Za-z0-9\-._~+/]+=*',
    caseSensitive: false,
  );
  static final RegExp _jwtRegex = RegExp(
    r'\beyJ[A-Za-z0-9_-]+\.[A-Za-z0-9_-]+\.[A-Za-z0-9_-]*\b',
  );
  static final RegExp _emailRegex = RegExp(
    r'[A-Za-z0-9._%+-]+@[A-Za-z0-9.-]+\.[A-Za-z]{2,}',
  );
  static final RegExp _phoneRegex = RegExp(
    r'(?:\+?\d[\d\s\-()]{7,16}\d)',
  );
  static final RegExp _otpRegex = RegExp(
    r'\b(?:otp|totp|pin|code)\s*[:=]\s*\d{4,8}\b',
    caseSensitive: false,
  );
  static final RegExp _paymentSecretRegex = RegExp(
    r'\b(?:sk_live|sk_test|pk_live|pk_test|rk_live|whsec|acct)_[A-Za-z0-9]+\b',
  );

  /// Scrubs bearer tokens, JWTs, emails, phones, OTP codes, and secret tokens from [input].
  static String sanitizeText(String input) {
    return input
        .replaceAll(_bearerRegex, 'Bearer $_redacted')
        .replaceAll(_jwtRegex, _redacted)
        .replaceAll(_emailRegex, _redacted)
        .replaceAll(_otpRegex, 'otp=$_redacted')
        .replaceAll(_phoneRegex, _redacted)
        .replaceAll(_paymentSecretRegex, _redacted);
  }

  /// Backward-compatible alias for [sanitizeText].
  static String sanitizeString(String input) => sanitizeText(input);

  /// Recursively scrubs sensitive keys and string values from [input].
  static Map<String, Object?> sanitizeAttributes(Map<String, Object?> input) {
    final result = <String, Object?>{};
    for (final entry in input.entries) {
      final lowerKey = entry.key.toLowerCase();
      if (_sensitiveKeys.contains(lowerKey) ||
          lowerKey.endsWith('_secret') ||
          lowerKey.startsWith('secret_') ||
          lowerKey.contains('private_key')) {
        result[entry.key] = _redacted;
      } else if (entry.value is Map<String, Object?>) {
        result[entry.key] = sanitizeAttributes(
          entry.value! as Map<String, Object?>,
        );
      } else if (entry.value is List<Object?>) {
        result[entry.key] = (entry.value! as List<Object?>)
            .map((e) => e is String ? sanitizeText(e) : e)
            .toList(growable: false);
      } else if (entry.value is String) {
        result[entry.key] = sanitizeText(entry.value! as String);
      } else {
        result[entry.key] = entry.value;
      }
    }
    return result;
  }

  /// Backward-compatible alias for [sanitizeAttributes].
  static Map<String, Object?> sanitizeMap(Map<String, Object?> input) =>
      sanitizeAttributes(input);
}
