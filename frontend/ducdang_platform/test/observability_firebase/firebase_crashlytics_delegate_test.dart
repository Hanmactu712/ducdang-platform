import 'package:ducdang_platform/observability_firebase.dart';
import 'package:firebase_crashlytics/firebase_crashlytics.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:mocktail/mocktail.dart';

class _MockFirebaseCrashlytics extends Mock implements FirebaseCrashlytics {}

void main() {
  setUpAll(() {
    registerFallbackValue(StackTrace.empty);
  });

  test(
    'FirebaseCrashlyticsDelegate forwards calls to FirebaseCrashlytics',
    () async {
      final mock = _MockFirebaseCrashlytics();
      final st = StackTrace.current;
      when(
        () => mock.recordError(
          any<Object>(),
          any<StackTrace>(),
          fatal: any<bool>(named: 'fatal'),
          information: any<Iterable<Object>>(named: 'information'),
        ),
      ).thenAnswer((_) async {});
      when(() => mock.log(any<String>())).thenAnswer((_) async {});
      when(() => mock.setUserIdentifier(any<String>()))
          .thenAnswer((_) async {});

      final delegate = FirebaseCrashlyticsDelegate(mock);
      await delegate.recordError('boom', st, fatal: true, information: ['k=v']);
      delegate
        ..log('crumb')
        ..setUserIdentifier('pseudo-1');

      verify(
        () => mock.recordError(
          'boom',
          st,
          fatal: true,
          information: const ['k=v'],
        ),
      ).called(1);
      verify(() => mock.log('crumb')).called(1);
      verify(() => mock.setUserIdentifier('pseudo-1')).called(1);
    },
  );
}
