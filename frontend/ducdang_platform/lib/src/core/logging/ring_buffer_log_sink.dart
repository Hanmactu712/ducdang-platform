import 'dart:collection';

import 'log_entry.dart';
import 'log_sink.dart';

/// Bounded in-memory [LogSink] retaining the most recent [capacity] entries.
///
class RingBufferLogSink implements LogSink {
  /// Creates a [RingBufferLogSink] with maximum [capacity] entries.
  RingBufferLogSink({this.capacity = 200})
      : assert(capacity > 0, 'capacity must be > 0');

  /// Maximum number of retained entries.
  final int capacity;

  final ListQueue<LogEntry> _buffer = ListQueue<LogEntry>();

  /// Returns an immutable snapshot of retained entries in chronological order.
  List<LogEntry> get snapshot => List<LogEntry>.unmodifiable(_buffer);

  /// Clears all retained entries.
  void clear() => _buffer.clear();

  @override
  void write(LogEntry entry) {
    if (_buffer.length >= capacity) {
      _buffer.removeFirst();
    }
    _buffer.addLast(entry);
  }
}
