import 'dart:developer' as developer;

import 'log_entry.dart';
import 'log_sink.dart';

/// [LogSink] emitting redacted structured entries via `dart:developer.log`.
///
class ConsoleLogSink implements LogSink {
  /// Creates a [ConsoleLogSink].
  const ConsoleLogSink();

  @override
  void write(LogEntry entry) {
    developer.log(
      '[${entry.level.name.toUpperCase()}] ${entry.message} '
      'attributes=${entry.attributes}',
      name: entry.loggerName,
      time: entry.timestampUtc,
      error: entry.error,
      stackTrace: entry.stackTrace,
    );
  }
}
