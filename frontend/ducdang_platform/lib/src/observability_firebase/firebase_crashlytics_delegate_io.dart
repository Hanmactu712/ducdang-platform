import 'package:firebase_crashlytics/firebase_crashlytics.dart';

import 'crashlytics_delegate.dart';

/// Default delegate backed by `FirebaseCrashlytics.instance` on mobile/IO platforms.
class FirebaseCrashlyticsDelegate implements CrashlyticsDelegate {
  /// Creates a [FirebaseCrashlyticsDelegate].
  FirebaseCrashlyticsDelegate([FirebaseCrashlytics? instance])
      : _instance = instance;

  FirebaseCrashlytics? _instance;

  FirebaseCrashlytics get _crashlytics =>
      _instance ??= FirebaseCrashlytics.instance;

  @override
  Future<void> recordError(
    Object error,
    StackTrace stackTrace, {
    bool fatal = false,
    List<Object> information = const <Object>[],
  }) =>
      _crashlytics.recordError(
        error,
        stackTrace,
        fatal: fatal,
        information: information,
      );

  @override
  void log(String message) => _crashlytics.log(message);

  @override
  void setUserIdentifier(String identifier) {
    _crashlytics.setUserIdentifier(identifier);
  }
}
