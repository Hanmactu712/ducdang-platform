import 'package:ducdang_platform/core.dart';
import 'package:ducdang_platform/observability_firebase.dart';
import 'package:flutter_test/flutter_test.dart';

class _FakeCrashlyticsPort implements CrashlyticsDelegate {
  final List<String> errors = <String>[];
  final List<String> logs = <String>[];
  String? userId;

  @override
  Future<void> recordError(
    Object error,
    StackTrace stackTrace, {
    bool fatal = false,
    List<Object> information = const <Object>[],
  }) async {
    errors.add(error.toString());
  }

  @override
  void log(String message) => logs.add(message);

  @override
  void setUserIdentifier(String identifier) => userId = identifier;
}

void main() {
  test('is a no-op when isWebOverride is true', () async {
    final port = _FakeCrashlyticsPort();
    final sink = FirebaseCrashlyticsMonitoringSink(
      delegate: port,
      isWebOverride: true,
    );

    await sink.recordError('alice@example.com', StackTrace.current);
    sink
      ..addBreadcrumb('visited /wallet')
      ..setUserId('u-1');
    await sink.recordEvent(
      MonitoringEvent(
        name: 'evt',
        severity: LogLevel.info,
        timestampUtc: DateTime.utc(2026, 12, 27),
      ),
    );

    expect(port.errors, isEmpty);
    expect(port.logs, isEmpty);
    expect(port.userId, isNull);
  });

  test('redacts PII before delegating on mobile', () async {
    final port = _FakeCrashlyticsPort();
    final sink = FirebaseCrashlyticsMonitoringSink(
      delegate: port,
      isWebOverride: false,
    );

    await sink.recordError(
      'crash for alice@example.com Bearer eyJaaa.bbb.ccc',
      StackTrace.current,
      attributes: const {'email': 'alice@example.com'},
    );
    await sink.recordEvent(
      MonitoringEvent(
        name: 'login alice@example.com',
        severity: LogLevel.warning,
        timestampUtc: DateTime.utc(2026, 12, 27),
        attributes: const {'phone': '+84901234567'},
      ),
    );
    sink
      ..addBreadcrumb('phone +84901234567')
      ..setUserId('pseudo-42')
      ..setUserId(null);

    expect(port.errors.single, isNot(contains('alice@example.com')));
    expect(port.errors.single, isNot(contains('eyJaaa.bbb.ccc')));
    expect(port.logs.length, 2);
    expect(port.logs.first, isNot(contains('alice@example.com')));
    expect(port.logs.first, isNot(contains('+84901234567')));
    expect(port.logs.last, isNot(contains('+84901234567')));
    expect(port.userId, '');
  });
}
