import 'package:equatable/equatable.dart';
import 'package:meta/meta.dart';

import 'log_entry.dart';

/// Structured monitoring / telemetry event sent to monitoring sinks.
///
@immutable
class MonitoringEvent extends Equatable {
  /// Creates a [MonitoringEvent].
  const MonitoringEvent({
    required this.name,
    required this.severity,
    required this.timestampUtc,
    this.attributes = const <String, Object?>{},
    this.breadcrumbs = const <String>[],
    this.error,
    this.stackTrace,
  });

  /// Event name (e.g. `'checkout_failed'`).
  final String name;

  /// Severity level.
  final LogLevel severity;

  /// UTC timestamp when the event occurred.
  final DateTime timestampUtc;

  /// Event attributes (sanitized before transmission).
  final Map<String, Object?> attributes;

  /// Recent sanitized navigation/action breadcrumbs.
  final List<String> breadcrumbs;

  /// Optional error string.
  final Object? error;

  /// Optional stack trace.
  final StackTrace? stackTrace;

  @override
  List<Object?> get props => [
        name,
        severity,
        timestampUtc,
        attributes,
        breadcrumbs,
        error,
        stackTrace,
      ];
}
