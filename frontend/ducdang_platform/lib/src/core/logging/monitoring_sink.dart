import 'monitoring_event.dart';

/// Pluggable monitoring destination for errors, events, breadcrumbs, and user context.
///
abstract interface class MonitoringSink {
  /// Records an application error with optional [attributes] and [fatal] flag.
  Future<void> recordError(
    Object error,
    StackTrace stackTrace, {
    Map<String, Object?> attributes = const <String, Object?>{},
    bool fatal = false,
  });

  /// Records a structured monitoring [event].
  Future<void> recordEvent(MonitoringEvent event);

  /// Records a breadcrumb message.
  void addBreadcrumb(
    String message, {
    Map<String, Object?> attributes = const <String, Object?>{},
  });

  /// Sets or clears the pseudonymous user identifier.
  void setUserId(String? pseudonymousUserId);
}
