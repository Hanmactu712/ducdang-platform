import '../utils/clock_provider.dart';
import 'console_log_sink.dart';
import 'log_entry.dart';
import 'log_sink.dart';
import 'pii_sanitizer.dart';

/// Structured PII-sanitizing logger dispatching to pluggable [LogSink]s.
///
class PlatformLogger {
  /// Creates a [PlatformLogger].
  PlatformLogger({
    this.name = 'platform',
    List<LogSink>? sinks,
    this.correlationIdProvider,
    this.traceIdProvider,
    this.spanIdProvider,
    this.userIdProvider,
    ClockProvider clock = defaultSystemClock,
  })  : _sinks = List<LogSink>.unmodifiable(sinks ?? const [ConsoleLogSink()]),
        _clock = clock;

  /// Logical logger name.
  final String name;

  final List<LogSink> _sinks;
  final ClockProvider _clock;

  /// Optional provider supplying the active correlation ID.
  final String? Function()? correlationIdProvider;

  /// Optional provider supplying the active W3C trace ID.
  final String? Function()? traceIdProvider;

  /// Optional provider supplying the active W3C span ID.
  final String? Function()? spanIdProvider;

  /// Optional provider supplying a pseudonymous user ID.
  final String? Function()? userIdProvider;

  /// Logs a [LogLevel.trace] message.
  void trace(String message, {Map<String, Object?>? attributes}) =>
      _log(LogLevel.trace, message, attributes: attributes);

  /// Logs a [LogLevel.debug] message.
  void debug(String message, {Map<String, Object?>? attributes}) =>
      _log(LogLevel.debug, message, attributes: attributes);

  /// Logs a [LogLevel.info] message.
  void info(String message, {Map<String, Object?>? attributes}) =>
      _log(LogLevel.info, message, attributes: attributes);

  /// Logs a [LogLevel.warning] message.
  void warning(
    String message, {
    Object? error,
    StackTrace? stackTrace,
    Map<String, Object?>? attributes,
  }) =>
      _log(
        LogLevel.warning,
        message,
        error: error,
        stackTrace: stackTrace,
        attributes: attributes,
      );

  /// Logs a [LogLevel.error] message.
  void error(
    String message, {
    Object? error,
    StackTrace? stackTrace,
    Map<String, Object?>? attributes,
  }) =>
      _log(
        LogLevel.error,
        message,
        error: error,
        stackTrace: stackTrace,
        attributes: attributes,
      );

  /// Logs a [LogLevel.fatal] message.
  void fatal(
    String message, {
    Object? error,
    StackTrace? stackTrace,
    Map<String, Object?>? attributes,
  }) =>
      _log(
        LogLevel.fatal,
        message,
        error: error,
        stackTrace: stackTrace,
        attributes: attributes,
      );

  void _log(
    LogLevel level,
    String message, {
    Object? error,
    StackTrace? stackTrace,
    Map<String, Object?>? attributes,
  }) {
    final sanitizedMessage = PiiSanitizer.sanitizeText(message);
    final sanitizedError =
        error != null ? PiiSanitizer.sanitizeText(error.toString()) : null;
    final rawUserId = userIdProvider?.call();
    final sanitizedUserId =
        rawUserId != null ? PiiSanitizer.sanitizeText(rawUserId) : null;
    final sanitizedAttrs = attributes != null
        ? PiiSanitizer.sanitizeAttributes(attributes)
        : const <String, Object?>{};

    final entry = LogEntry(
      timestampUtc: _clock(),
      level: level,
      message: sanitizedMessage,
      loggerName: name,
      correlationId: correlationIdProvider?.call(),
      traceId: traceIdProvider?.call(),
      spanId: spanIdProvider?.call(),
      userId: sanitizedUserId,
      attributes: sanitizedAttrs,
      error: sanitizedError,
      stackTrace: stackTrace,
    );

    for (final sink in _sinks) {
      sink.write(entry);
    }
  }
}
