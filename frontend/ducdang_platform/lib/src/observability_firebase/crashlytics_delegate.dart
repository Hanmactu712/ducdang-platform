/// Minimal testable port abstracting crash reporting operations.
abstract interface class CrashlyticsDelegate {
  /// Reports an error and stack trace to the crash reporter.
  Future<void> recordError(
    Object error,
    StackTrace stackTrace, {
    bool fatal = false,
    List<Object> information = const <Object>[],
  });

  /// Records a diagnostic breadcrumb message.
  void log(String message);

  /// Associates a pseudonymous user identifier.
  void setUserIdentifier(String identifier);
}
