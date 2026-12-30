import 'dart:collection';

import 'monitoring_event.dart';
import 'monitoring_sink.dart';
import 'pii_sanitizer.dart';

/// Bounded in-memory [MonitoringSink] useful for diagnostics panels and tests.
///
class RingBufferMonitoringSink implements MonitoringSink {
  /// Creates a [RingBufferMonitoringSink].
  RingBufferMonitoringSink({this.capacity = 200})
      : assert(capacity > 0, 'capacity must be > 0');

  /// Maximum entries retained per ring buffer.
  final int capacity;

  final ListQueue<MonitoringEvent> _events = ListQueue<MonitoringEvent>();
  final ListQueue<String> _errors = ListQueue<String>();
  final ListQueue<String> _breadcrumbs = ListQueue<String>();
  String? _userId;

  /// Recorded sanitized events.
  List<MonitoringEvent> get events =>
      List<MonitoringEvent>.unmodifiable(_events);

  /// Recorded sanitized error strings.
  List<String> get errors => List<String>.unmodifiable(_errors);

  /// Recorded sanitized breadcrumbs.
  List<String> get breadcrumbs => List<String>.unmodifiable(_breadcrumbs);

  /// Current pseudonymous user ID.
  String? get userId => _userId;

  @override
  Future<void> recordError(
    Object error,
    StackTrace stackTrace, {
    Map<String, Object?> attributes = const <String, Object?>{},
    bool fatal = false,
  }) async {
    _push(_errors, PiiSanitizer.sanitizeText(error.toString()));
  }

  @override
  Future<void> recordEvent(MonitoringEvent event) async {
    _push(
      _events,
      MonitoringEvent(
        name: PiiSanitizer.sanitizeText(event.name),
        severity: event.severity,
        timestampUtc: event.timestampUtc,
        attributes: PiiSanitizer.sanitizeAttributes(event.attributes),
        breadcrumbs: event.breadcrumbs
            .map(PiiSanitizer.sanitizeText)
            .toList(growable: false),
        error: event.error != null
            ? PiiSanitizer.sanitizeText(event.error.toString())
            : null,
        stackTrace: event.stackTrace,
      ),
    );
  }

  @override
  void addBreadcrumb(
    String message, {
    Map<String, Object?> attributes = const <String, Object?>{},
  }) {
    _push(_breadcrumbs, PiiSanitizer.sanitizeText(message));
  }

  @override
  void setUserId(String? pseudonymousUserId) {
    _userId = pseudonymousUserId != null
        ? PiiSanitizer.sanitizeText(pseudonymousUserId)
        : null;
  }

  void _push<T>(ListQueue<T> queue, T value) {
    if (queue.length >= capacity) {
      queue.removeFirst();
    }
    queue.addLast(value);
  }
}
