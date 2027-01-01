import 'dart:async';
import 'dart:convert';
import 'dart:typed_data';

import 'package:dio/dio.dart';
import 'package:ducdang_platform/core.dart';
import 'package:flutter_bloc/flutter_bloc.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:go_router/go_router.dart';
import 'package:material_ui/material_ui.dart';
import 'package:shared_preferences/shared_preferences.dart';

class _TestBloc extends SafeBloc<int, int> {
  _TestBloc() : super(0) {
    onSafe<int>((event, emit) async => safeEmit(emit, event));
  }
}

class _DummyCubit extends SafeCubit<int> {
  _DummyCubit() : super(0);
  void setVal(int v) => safeEmit(v);
}

void main() {
  test(
    'SharedPreferencesService, StreamListenableAdapter, PlatformBlocObserver',
    () async {
      SharedPreferences.setMockInitialValues(<String, Object>{});
      final prefs = SharedPreferencesService();
      await prefs.setString('k', 'v');
      expect(await prefs.getString('k'), 'v');
      await prefs.setBool('b', value: true);
      expect(await prefs.getBool('b'), isTrue);
      await prefs.remove('k');
      expect(await prefs.getString('k'), isNull);

      final ctrl = StreamController<int>.broadcast();
      final adapter = StreamListenableAdapter(ctrl.stream);
      var hits = 0;
      adapter.addListener(() => hits++);
      ctrl
        ..add(1)
        ..addError(Exception('e'));
      await Future<void>.delayed(Duration.zero);
      expect(hits, 2);
      adapter.dispose();
      await ctrl.close();

      final sink = RingBufferLogSink();
      final logger = PlatformLogger(sinks: [sink]);
      final observer = PlatformBlocObserver(logger: logger);
      final bloc = _TestBloc();
      final cubit = _DummyCubit();
      observer
        ..onTransition(
          bloc,
          const Transition<int, int>(
            currentState: 0,
            event: 1,
            nextState: 1,
          ),
        )
        ..onChange(cubit, const Change<int>(currentState: 0, nextState: 1))
        ..onError(cubit, StateError('boom'), StackTrace.current);
      expect(sink.snapshot.length, greaterThanOrEqualTo(3));
      await bloc.close();
      await cubit.close();
    },
  );

  test('ProblemDetails, TelemetryInterceptor, SecureTransportPolicy, and Clipboard/Media', () async {
    final problem = ProblemDetails.fromJson(const <String, dynamic>{
      'type': 'https://errors.example/bad',
      'title': 'Bad',
      'status': 422,
      'detail': 'Invalid',
      'instance': '/orders',
      'errorCode': 'ERR_INVALID',
      'correlationId': 'corr-1',
      'errors': {
        'email': ['invalid'],
        'code': 'short',
      },
    });
    expect(problem.errors?['email'], ['invalid']);
    expect(problem.errors?['code'], ['short']);
    expect(problem.toJson()['errorCode'], 'ERR_INVALID');
    expect(problem.props.length, 8);

    final telemetry = TelemetryInterceptor(
      logger: PlatformLogger(sinks: [RingBufferLogSink()]),
    );
    final options = RequestOptions(path: '/ping');
    final handler = RequestInterceptorHandler();
    telemetry.onRequest(options, handler);
    expect(options.headers['traceparent'], isNotNull);
    expect(options.headers['X-Correlation-Id'], isNotNull);

    expect(
      SecureTransportPolicy.validateUrl(
        'http://localhost:8080',
        name: 'api',
        isDebugBuild: true,
      ),
      'http://localhost:8080',
    );
    expect(
      SecureTransportPolicy.validateUrl(
        'https://api.example.com',
        name: 'api',
        isDebugBuild: false,
      ),
      'https://api.example.com',
    );

    final logEntry = LogEntry(
      level: LogLevel.info,
      loggerName: 'test',
      message: 'hello',
      timestampUtc: DateTime.utc(2026, 12, 27),
      attributes: const {'k': 'v'},
    );
    expect(logEntry.message, 'hello');

    final monEvt = MonitoringEvent(
      name: 'ev',
      severity: LogLevel.info,
      timestampUtc: DateTime.utc(2026, 12, 27),
    );
    expect(monEvt.props.length, 7);

    const export = DefaultMediaExportService();
    final payload = MediaPayload(
      bytes: Uint8List.fromList(utf8.encode('abc')),
      fileName: 'a.txt',
      mimeType: 'text/plain',
    );
    expect(payload.bytes.length, 3);
    expect(export, isNotNull);
  });

  testWidgets(
    'PlatformRouteDefinition validates params and navigates via GoRouter',
    (tester) async {
      final def = PlatformRouteDefinition(
        path: '/items/:id',
        name: 'item',
        pathParams: const [
          PlatformRouteParamRule<String>(
            name: 'id',
            parse: RouteParamValidator.validateSafeId,
          ),
        ],
        pageBuilder: (_, state) => Text('Item ${state.pathParams['id']}'),
      );
      final router = GoRouter(
        initialLocation: '/items/abc-123',
        routes: [
          def.toGoRoute(notFoundBuilder: (_, _) => const Text('NotFound')),
        ],
      );
      addTearDown(router.dispose);

      await tester.pumpWidget(MaterialApp.router(routerConfig: router));
      await tester.pumpAndSettle();
      expect(find.text('Item abc-123'), findsOneWidget);

      router.go('/items/bad!id');
      await tester.pumpAndSettle();
      expect(find.text('NotFound'), findsOneWidget);
    },
  );

  test(
    'PlatformLogger all severities and PlatformNavigationObserver lifecycle',
    () async {
      final ring = RingBufferLogSink();
      final logger =
          PlatformLogger(
              sinks: [ring],
              correlationIdProvider: () => 'c1',
              traceIdProvider: () => 't1',
              spanIdProvider: () => 's1',
              userIdProvider: () => 'u1',
            )
            ..trace('t')
            ..debug('d')
            ..info('i')
            ..warning('w')
            ..error('e', error: StateError('x'), stackTrace: StackTrace.current)
            ..fatal('f');
      expect(ring.snapshot.length, 6);
      expect(logger.name, 'platform');

      final facade = MonitoringFacade(sinks: [RingBufferMonitoringSink()]);
      final nav = PlatformNavigationObserver(monitoring: facade);
      final routeA = MaterialPageRoute<void>(
        settings: const RouteSettings(name: '/a'),
        builder: (_) => const SizedBox.shrink(),
      );
      final routeB = MaterialPageRoute<void>(
        settings: const RouteSettings(name: '/b'),
        builder: (_) => const SizedBox.shrink(),
      );
      nav
        ..didPush(routeA, null)
        ..didReplace(newRoute: routeB, oldRoute: routeA)
        ..didPop(routeB, routeA);

      final tracker = StartupPerformanceTracker()
        ..mark('boot')
        ..mark('interactive');
      expect(tracker.marks.length, 2);

      const auth = AuthBuildConfig(oauthServerClientId: 'abc');
      expect(auth.webVapidKey, isNull);
      expect(
        () => AuthBuildConfig.fromEnvironment(
          oauthServerClientIdOverride: '',
          isDebugBuild: false,
        ),
        throwsA(isA<PlatformConfigValidationException>()),
      );
      expect(
        AuthBuildConfig.fromEnvironment(
          oauthServerClientIdOverride: 'cid',
          webVapidKeyOverride: 'vapid',
          isDebugBuild: false,
        ).webVapidKey,
        'vapid',
      );
      expect(ClientPlatform.resolve(isWeb: true), ClientPlatform.webCheckout);
      expect(
        ClientPlatform.resolve(isWeb: false),
        ClientPlatform.companionSyncOnly,
      );
      const sse = SseEvent(data: 'hi', event: 'msg', id: '1');
      expect(sse.data, 'hi');
      expect(sse.event, 'msg');
      expect(sse.props.length, 3);
      expect(
        const PlatformGraphQlException(message: 'gql').toString(),
        contains('gql'),
      );
      expect(
        const PlatformConfigValidationException(['bad']).toString(),
        contains('bad'),
      );
      expect(
        MediaPayload(
          bytes: Uint8List(0),
          fileName: 'f',
          mimeType: 'text/plain',
          textContent: 'body',
        ).textContent,
        'body',
      );
      final vault = InMemorySecureStorageVault();
      await vault.write('auth_token', 'tok');
      await vault.write('ns:a', '1');
      await vault.write('ns:b', '2');
      expect((await vault.listKeys()).length, 3);
      expect(await vault.getAuthToken(), 'tok');
      await vault.delete('ns:a');
      expect(await vault.read('ns:a'), isNull);
      expect(await vault.read('ns:b'), '2');
      final sanitized = PiiSanitizer.sanitizeAttributes(const {
        'api_secret': 'supersecret',
        'nested': {'email': 'alice@example.com'},
        'list': ['+84901234567'],
      });
      expect(sanitized['api_secret'], isNot('supersecret'));
      await vault.deleteAll();
      expect(await vault.listKeys(), isEmpty);
    },
  );
}
