import 'package:flutter/foundation.dart' show kIsWeb;

import '../../core.dart';
import 'crashlytics_delegate.dart';
import 'firebase_crashlytics_delegate.dart';

/// Opt-in mobile [MonitoringSink] forwarding PII-sanitized errors and breadcrumbs
/// to Firebase Crashlytics. Strictly no-op on Web.
class FirebaseCrashlyticsMonitoringSink implements MonitoringSink {
  /// Creates a [FirebaseCrashlyticsMonitoringSink].
  FirebaseCrashlyticsMonitoringSink({
    CrashlyticsDelegate? delegate,
    bool? isWebOverride,
  })  : _delegate = delegate,
        _isWeb = isWebOverride ?? kIsWeb;

  final CrashlyticsDelegate? _delegate;
  final bool _isWeb;

  CrashlyticsDelegate get _effectiveDelegate =>
      _delegate ?? FirebaseCrashlyticsDelegate();

  @override
  Future<void> recordError(
    Object error,
    StackTrace stackTrace, {
    Map<String, Object?> attributes = const <String, Object?>{},
    bool fatal = false,
  }) async {
    if (_isWeb) return;
    final sanitizedError = PiiSanitizer.sanitizeText(error.toString());
    final sanitizedAttrs = PiiSanitizer.sanitizeAttributes(attributes);
    await _effectiveDelegate.recordError(
      sanitizedError,
      stackTrace,
      fatal: fatal,
      information: sanitizedAttrs.entries
          .map((e) => '${e.key}=${e.value}')
          .toList(growable: false),
    );
  }

  @override
  Future<void> recordEvent(MonitoringEvent event) async {
    if (_isWeb) return;
    final attrs = PiiSanitizer.sanitizeAttributes(event.attributes);
    _effectiveDelegate.log(
      'event:${PiiSanitizer.sanitizeText(event.name)} '
      'severity=${event.severity.name} attrs=$attrs',
    );
  }

  @override
  void addBreadcrumb(
    String message, {
    Map<String, Object?> attributes = const <String, Object?>{},
  }) {
    if (_isWeb) return;
    _effectiveDelegate.log(PiiSanitizer.sanitizeText(message));
  }

  @override
  void setUserId(String? pseudonymousUserId) {
    if (_isWeb) return;
    _effectiveDelegate.setUserIdentifier(
      pseudonymousUserId != null
          ? PiiSanitizer.sanitizeText(pseudonymousUserId)
          : '',
    );
  }
}
