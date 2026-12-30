import 'dart:async';
import 'dart:ui' show PlatformDispatcher;

import 'package:flutter/foundation.dart' show FlutterError, FlutterErrorDetails;

import '../utils/clock_provider.dart';
import 'log_entry.dart';
import 'monitoring_event.dart';
import 'monitoring_sink.dart';
import 'pii_sanitizer.dart';

/// Unified facade fanning errors, events, breadcrumbs, and global error hooks
/// out to one or more pluggable [MonitoringSink]s.
///
class MonitoringFacade {
  /// Creates a [MonitoringFacade].
  MonitoringFacade({
    required List<MonitoringSink> sinks,
    ClockProvider clock = defaultSystemClock,
  })  : _sinks = List<MonitoringSink>.unmodifiable(sinks),
        _clock = clock;

  final List<MonitoringSink> _sinks;
  final ClockProvider _clock;

  /// Installs global `FlutterError.onError` and `PlatformDispatcher.onError` hooks.
  void installGlobalErrorHandlers() {
    FlutterError.onError = (FlutterErrorDetails details) {
      unawaited(
        recordError(
          details.exception,
          details.stack ?? StackTrace.current,
          attributes: <String, Object?>{
            if (details.library != null) 'library': details.library,
          },
          fatal: !details.silent,
        ),
      );
    };

    PlatformDispatcher.instance.onError = (Object error, StackTrace stack) {
      unawaited(recordError(error, stack, fatal: true));
      return true;
    };
  }

  /// Records a sanitized error across all registered sinks.
  Future<void> recordError(
    Object error,
    StackTrace stackTrace, {
    Map<String, Object?> attributes = const <String, Object?>{},
    bool fatal = false,
  }) async {
    final sanitizedError = PiiSanitizer.sanitizeText(error.toString());
    final sanitizedAttrs = PiiSanitizer.sanitizeAttributes(attributes);
    for (final sink in _sinks) {
      await sink.recordError(
        sanitizedError,
        stackTrace,
        attributes: sanitizedAttrs,
        fatal: fatal,
      );
    }
  }

  /// Records a sanitized monitoring event across all registered sinks.
  Future<void> recordEvent(
    String name, {
    LogLevel severity = LogLevel.info,
    Map<String, Object?> attributes = const <String, Object?>{},
  }) async {
    final event = MonitoringEvent(
      name: PiiSanitizer.sanitizeText(name),
      severity: severity,
      timestampUtc: _clock(),
      attributes: PiiSanitizer.sanitizeAttributes(attributes),
    );
    for (final sink in _sinks) {
      await sink.recordEvent(event);
    }
  }

  /// Adds a sanitized breadcrumb across all registered sinks.
  void addBreadcrumb(
    String message, {
    Map<String, Object?> attributes = const <String, Object?>{},
  }) {
    final sanitized = PiiSanitizer.sanitizeText(message);
    final sanitizedAttrs = PiiSanitizer.sanitizeAttributes(attributes);
    for (final sink in _sinks) {
      sink.addBreadcrumb(sanitized, attributes: sanitizedAttrs);
    }
  }

  /// Updates the pseudonymous user identifier on all registered sinks.
  void setUserId(String? pseudonymousUserId) {
    final sanitized = pseudonymousUserId != null
        ? PiiSanitizer.sanitizeText(pseudonymousUserId)
        : null;
    for (final sink in _sinks) {
      sink.setUserId(sanitized);
    }
  }
}
