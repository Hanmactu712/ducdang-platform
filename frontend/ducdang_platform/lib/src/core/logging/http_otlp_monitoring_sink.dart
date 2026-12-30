import 'package:flutter/foundation.dart' show kDebugMode;

import '../config/environment_config.dart';
import 'monitoring_event.dart';
import 'monitoring_sink.dart';
import 'pii_sanitizer.dart';

/// Callback sending a sanitized JSON monitoring payload over HTTP/OTLP.
typedef OtlpPayloadSender = Future<void> Function(
  Uri endpoint,
  Map<String, Object?> payload,
);

/// Transport-agnostic HTTP/OTLP [MonitoringSink] suitable for Web and mobile hosts.
///
/// Enforces HTTPS endpoints in non-debug builds and sanitizes all fields via
/// [PiiSanitizer] before invoking [sender].
///
class HttpOtlpMonitoringSink implements MonitoringSink {
  /// Creates an [HttpOtlpMonitoringSink], rejecting cleartext HTTP when `!isDebugBuild`.
  HttpOtlpMonitoringSink({
    required this.endpoint,
    required this.sender,
    this.isDebugBuild = kDebugMode,
  }) {
    if (!isDebugBuild && endpoint.scheme.toLowerCase() != 'https') {
      throw PlatformConfigValidationException([
        'HttpOtlpMonitoringSink endpoint "$endpoint" must use HTTPS in non-debug builds.',
      ]);
    }
  }

  /// Target OTLP/HTTP JSON collector URI.
  final Uri endpoint;

  /// Host-provided transport callback.
  final OtlpPayloadSender sender;

  /// Whether cleartext HTTP is allowed (debug builds only).
  final bool isDebugBuild;

  String? _userId;
  final List<String> _breadcrumbs = <String>[];

  @override
  Future<void> recordError(
    Object error,
    StackTrace stackTrace, {
    Map<String, Object?> attributes = const <String, Object?>{},
    bool fatal = false,
  }) {
    return sender(
      endpoint,
      <String, Object?>{
        'type': 'error',
        'fatal': fatal,
        'error': PiiSanitizer.sanitizeText(error.toString()),
        'stackTrace': PiiSanitizer.sanitizeText(stackTrace.toString()),
        'userId': _userId,
        'breadcrumbs': List<String>.unmodifiable(_breadcrumbs),
        'attributes': PiiSanitizer.sanitizeAttributes(attributes),
      },
    );
  }

  @override
  Future<void> recordEvent(MonitoringEvent event) {
    return sender(
      endpoint,
      <String, Object?>{
        'type': 'event',
        'name': PiiSanitizer.sanitizeText(event.name),
        'severity': event.severity.name,
        'timestampUtc': event.timestampUtc.toIso8601String(),
        'userId': _userId,
        'breadcrumbs': List<String>.unmodifiable(_breadcrumbs),
        'attributes': PiiSanitizer.sanitizeAttributes(event.attributes),
        if (event.error != null)
          'error': PiiSanitizer.sanitizeText(event.error.toString()),
      },
    );
  }

  @override
  void addBreadcrumb(
    String message, {
    Map<String, Object?> attributes = const <String, Object?>{},
  }) {
    if (_breadcrumbs.length >= 50) {
      _breadcrumbs.removeAt(0);
    }
    _breadcrumbs.add(PiiSanitizer.sanitizeText(message));
  }

  @override
  void setUserId(String? pseudonymousUserId) {
    _userId = pseudonymousUserId != null
        ? PiiSanitizer.sanitizeText(pseudonymousUserId)
        : null;
  }
}
