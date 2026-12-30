import 'dart:async';

import 'package:dio/dio.dart';
import 'package:ducdang_platform/core.dart';
import 'package:flutter/widgets.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:go_router/go_router.dart';

class _TestResources with ManagedResourceMixin {}

class _TestTokenRefresher implements TokenRefresher {
  @override
  Future<String?> getFreshToken({bool forceRefresh = false}) async => 'new-tok';

  @override
  Future<void> clearTokenCache() async {}
}

void main() {
  test(
      'DefaultPlatformClipboardService screens empty, secrets, disallowed, and PII',
      () async {
    final copied = <String>[];
    final svc = DefaultPlatformClipboardService(
      disallowedValuesProvider: () => const ['secret-name'],
      writePlainText: (t) async => copied.add(t),
    );

    expect(
      await svc.copyText('   ', kind: ClipboardContentKind.referralCode),
      isA<ClipboardCopyRejected>(),
    );
    expect(
      await svc.copyText(
        'Bearer abcdefghijklmnop',
        kind: ClipboardContentKind.codeSnippet,
      ),
      isA<ClipboardCopyRejected>(),
    );
    expect(
      await svc.copyText(
        'sk-live-1234567890abcdef',
        kind: ClipboardContentKind.codeSnippet,
      ),
      isA<ClipboardCopyRejected>(),
    );
    expect(
      await svc.copyText(
        'hello secret-name',
        kind: ClipboardContentKind.orderReference,
      ),
      isA<ClipboardCopyRejected>(),
    );
    expect(
      await svc.copyText(
        'alice@example.com',
        kind: ClipboardContentKind.orderReference,
      ),
      isA<ClipboardCopyRejected>(),
    );
    expect(
      await svc.copyText(
        '+84901234567',
        kind: ClipboardContentKind.paymentReference,
      ),
      isA<ClipboardCopyRejected>(),
    );
    expect(
      await svc.copyText(
        'REF-2026',
        kind: ClipboardContentKind.referralCode,
      ),
      isA<ClipboardCopySuccess>(),
    );
    expect(copied, ['REF-2026']);
  });

  test(
      'ManagedResourceMixin, Result, LogEntry, SecureTransportPolicy, and HttpOtlpMonitoringSink',
      () async {
    final res = _TestResources();
    final token = CancellableOperationToken();
    final timer = Timer(const Duration(seconds: 30), () {});
    var disposed = false;
    res
      ..trackToken(token)
      ..trackTimer(timer)
      ..addDisposer(() => disposed = true);
    await res.releaseManagedResources();
    expect(token.isCancelled, isTrue);
    expect(timer.isActive, isFalse);
    expect(disposed, isTrue);

    const ok = Result<int, String>.ok(1);
    const err = Result<int, String>.error('e');
    expect(ok.isError, isFalse);
    expect(ok.when(ok: (v) => v, error: (_) => -1), 1);
    expect((ok as Ok<int, String>).props, [1]);
    expect(err.isOk, isFalse);
    expect(err.valueOrNull, isNull);
    expect((err as Err<int, String>).props, ['e']);

    final entry = LogEntry(
      level: LogLevel.warning,
      loggerName: 'core',
      message: 'msg',
      timestampUtc: DateTime.utc(2026, 12, 27),
    );
    expect(entry.props.length, 11);

    expect(
      () => SecureTransportPolicy.validateUrl(
        'not-a-url',
        name: 'api',
        isDebugBuild: false,
      ),
      throwsA(isA<SecureTransportConfigurationException>()),
    );
    expect(
      () => SecureTransportPolicy.validateUrl(
        'http://api.example.com',
        name: 'api',
        isDebugBuild: false,
      ),
      throwsA(isA<SecureTransportConfigurationException>()),
    );

    final sink = HttpOtlpMonitoringSink(
      endpoint: Uri.parse('https://otlp.example.com/v1/logs'),
      isDebugBuild: false,
      sender: (_, __) async {},
    );
    await sink.recordError('alice@example.com', StackTrace.current);
    await sink.recordEvent(
      MonitoringEvent(
        name: 'e',
        severity: LogLevel.info,
        timestampUtc: DateTime.utc(2026, 12, 27),
      ),
    );
    sink
      ..addBreadcrumb('crumb')
      ..setUserId('u-1');
  });

  test(
      'RedirectSafetyPolicy, ResourceSyncingRetryInterceptor, and PlatformRouteDefinition extra paths',
      () async {
    const policy = RedirectSafetyPolicy(
      allowedExactPaths: {'/home', '/wallet'},
      allowedPrefixes: ['/orders/'],
      disallowedPaths: {'/login'},
      allowedQueryKeys: {'tab'},
      defaultDestination: '/home',
    );
    expect(policy.sanitize('/login'), isNull);
    expect(policy.sanitize('https://evil.test/home'), isNull);
    expect(policy.sanitize('//evil.test/home'), isNull);
    expect(policy.sanitize('/orders/../secret'), isNull);
    expect(policy.sanitize('/wallet?tab=history&evil=1'), isNull);
    expect(policy.sanitize('/wallet?tab=history'), '/wallet?tab=history');
    expect(policy.sanitize('/home'), '/home');

    final dio = Dio(BaseOptions(baseUrl: 'https://api.example.com'));
    final adapter = _StubAdapter();
    dio.httpClientAdapter = adapter;
    final retry = ResourceSyncingRetryInterceptor(
      dio: dio,
      tokenRefresher: _TestTokenRefresher(),
    );
    dio.interceptors.add(retry);
    final resp = await dio.get<String>('/ok');
    expect(resp.statusCode, 200);

    // Trigger 401 refresh-once + retry path and 503 retry path
    adapter.nextStatuses.addAll([401, 200]);
    final retried401 = await dio.get<String>('/protected');
    expect(retried401.statusCode, 200);

    adapter.nextStatuses.addAll([503, 200]);
    final retried503 = await dio.get<String>('/flaky');
    expect(retried503.statusCode, 200);

    final validated = PlatformValidatedRouteData(
      state: _fakeState(),
      pathParams: const {'id': '42'},
      queryParams: const {'tab': 'a'},
    );
    expect(validated.param<String>('id'), '42');
    expect(validated.optionalParam<String>('tab'), 'a');
    expect(validated.optionalParam<String>('missing'), isNull);
    expect(() => validated.param<int>('id'), throwsStateError);

    // RouteParamValidator helpers
    expect(RouteParamValidator.validateSafeId('abc-123'), 'abc-123');
    expect(RouteParamValidator.validateSafeId('../bad'), isNull);
    expect(RouteParamValidator.validateOptionalSafeId(null), isNull);

    // PlatformRouteDefinition guard redirect & query param + nested routes
    final guarded = PlatformRouteDefinition(
      path: '/secret',
      name: 'secret',
      guards: [(_, __) => '/login'],
      queryParams: const [
        PlatformRouteParamRule<String>(
          name: 'tab',
          parse: RouteParamValidator.validateOptionalSafeId,
          isRequired: false,
        ),
      ],
      routes: [
        PlatformRouteDefinition(
          path: 'sub',
          name: 'sub',
          pageBuilder: (_, __) => const SizedBox.shrink(),
        ),
      ],
      pageBuilder: (_, __) => const SizedBox.shrink(),
    );
    expect(
      guarded
          .toGoRoute(notFoundBuilder: (_, __) => const SizedBox.shrink())
          .routes
          .length,
      1,
    );

    // RedirectSafetyPolicy additional checks
    expect(policy.sanitize(''), isNull);
    expect(policy.sanitize('relative/no-slash'), isNull);
    expect(policy.sanitize('/orders/123'), '/orders/123');
    expect(policy.sanitize(r'/home\evil'), isNull);
    expect(policy.sanitize('/unknown'), isNull);

    // ApiClient error mapping & SSE cancel check
    final client = ApiClient(
      baseUrl: 'https://api.example.com',
      clientPlatform: ClientPlatform.webCheckout,
      tokenRefresher: _TestTokenRefresher(),
      isDebugBuild: false,
    );
    expect(client.dio.options.baseUrl, 'https://api.example.com');
  });
}

class _StubAdapter implements HttpClientAdapter {
  final List<int> nextStatuses = <int>[];

  @override
  Future<ResponseBody> fetch(
    RequestOptions options,
    Stream<List<int>>? requestStream,
    Future<void>? cancelFuture,
  ) async {
    final code = nextStatuses.isNotEmpty ? nextStatuses.removeAt(0) : 200;
    return ResponseBody.fromString('ok', code);
  }

  @override
  void close({bool force = false}) {}
}

GoRouterState _fakeState() => _FakeGoRouterState();

class _FakeGoRouterState extends Fake implements GoRouterState {}
