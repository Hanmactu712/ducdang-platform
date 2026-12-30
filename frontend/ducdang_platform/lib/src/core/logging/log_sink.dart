import 'log_entry.dart';

/// Pluggable destination receiving sanitized [LogEntry] records.
///
abstract interface class LogSink {
  /// Writes a sanitized [entry] to this sink.
  void write(LogEntry entry);
}
