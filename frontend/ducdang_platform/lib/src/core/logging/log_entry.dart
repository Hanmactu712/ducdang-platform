import 'package:equatable/equatable.dart';
import 'package:meta/meta.dart';

/// Canonical structured log severity levels.
///
enum LogLevel {
  /// Ultra-fine diagnostic trace.
  trace,

  /// Development debug information.
  debug,

  /// Normal operational milestone.
  info,

  /// Recoverable abnormal condition.
  warning,

  /// Failure affecting an operation.
  error,

  /// Unrecoverable application failure.
  fatal,
}

/// Immutable redacted structured log entry.
///
@immutable
class LogEntry extends Equatable {
  /// Creates a [LogEntry].
  const LogEntry({
    required this.timestampUtc,
    required this.level,
    required this.message,
    required this.loggerName,
    this.correlationId,
    this.traceId,
    this.spanId,
    this.userId,
    this.attributes = const <String, Object?>{},
    this.error,
    this.stackTrace,
  });

  /// UTC timestamp when the entry was created.
  final DateTime timestampUtc;

  /// Severity level.
  final LogLevel level;

  /// PII-redacted message text.
  final String message;

  /// Logical logger name / category.
  final String loggerName;

  /// Optional distributed correlation ID.
  final String? correlationId;

  /// Optional W3C trace ID.
  final String? traceId;

  /// Optional W3C span ID.
  final String? spanId;

  /// Optional pseudonymous user identifier.
  final String? userId;

  /// PII-redacted structured attributes.
  final Map<String, Object?> attributes;

  /// Optional redacted error string.
  final Object? error;

  /// Optional stack trace.
  final StackTrace? stackTrace;

  @override
  List<Object?> get props => [
        timestampUtc,
        level,
        message,
        loggerName,
        correlationId,
        traceId,
        spanId,
        userId,
        attributes,
        error,
        stackTrace,
      ];
}
