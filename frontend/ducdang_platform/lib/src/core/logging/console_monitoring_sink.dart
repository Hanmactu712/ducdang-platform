import 'monitoring_event.dart';
import 'monitoring_sink.dart';
import 'pii_sanitizer.dart';
import 'platform_logger.dart';

/// [MonitoringSink] delegating output strictly through [PlatformLogger].
///
class ConsoleMonitoringSink implements MonitoringSink {
  /// Creates a [ConsoleMonitoringSink].
  const ConsoleMonitoringSink(this._logger);

  final PlatformLogger _logger;

  @override
  Future<void> recordError(
    Object error,
    StackTrace stackTrace, {
    Map<String, Object?> attributes = const <String, Object?>{},
    bool fatal = false,
  }) async {
    final sanitizedAttrs = PiiSanitizer.sanitizeAttributes(attributes);
    if (fatal) {
      _logger.fatal(
        'Monitoring fatal error',
        error: error,
        stackTrace: stackTrace,
        attributes: sanitizedAttrs,
      );
    } else {
      _logger.error(
        'Monitoring error',
        error: error,
        stackTrace: stackTrace,
        attributes: sanitizedAttrs,
      );
    }
  }

  @override
  Future<void> recordEvent(MonitoringEvent event) async {
    _logger.info(
      'Monitoring event: ${event.name}',
      attributes: PiiSanitizer.sanitizeAttributes(event.attributes),
    );
  }

  @override
  void addBreadcrumb(
    String message, {
    Map<String, Object?> attributes = const <String, Object?>{},
  }) {
    _logger.debug(
      'Breadcrumb: $message',
      attributes: PiiSanitizer.sanitizeAttributes(attributes),
    );
  }

  @override
  void setUserId(String? pseudonymousUserId) {
    _logger.debug(
      'Monitoring user context updated',
      attributes: <String, Object?>{
        'hasUser': pseudonymousUserId != null && pseudonymousUserId.isNotEmpty,
      },
    );
  }
}
