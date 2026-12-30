import 'crashlytics_delegate.dart';

/// Web/unsupported no-op implementation of [CrashlyticsDelegate].
class FirebaseCrashlyticsDelegate implements CrashlyticsDelegate {
  /// Creates a no-op [FirebaseCrashlyticsDelegate].
  FirebaseCrashlyticsDelegate([Object? _]);

  @override
  Future<void> recordError(
    Object error,
    StackTrace stackTrace, {
    bool fatal = false,
    List<Object> information = const <Object>[],
  }) async {}

  @override
  void log(String message) {}

  @override
  void setUserIdentifier(String identifier) {}
}
