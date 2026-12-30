import 'dart:convert';
import 'dart:typed_data';

import 'package:dio/dio.dart';
import 'package:ducdang_platform/core.dart';
import 'package:flutter/material.dart';
import 'package:flutter_test/flutter_test.dart';

class _FakeTokenRefresher implements TokenRefresher {
  @override
  Future<String?> getFreshToken({bool forceRefresh = false}) async =>
      'tok-fresh';

  @override
  Future<void> clearTokenCache() async {}
}

void main() {
  test(
      'Result, IdempotencyKey, Debouncer, PagedResult, and AppException work cleanly',
      () async {
    const ok = Result<int, String>.ok(42);
    const err = Result<int, String>.error('boom');
    expect(ok.isOk, isTrue);
    expect(ok.valueOrNull, 42);
    expect(ok.errorOrNull, isNull);
    expect(err.isError, isTrue);
    expect(err.errorOrNull, 'boom');
    expect(err.when(ok: (v) => '$v', error: (e) => e), 'boom');

    final key = IdempotencyKey.generate();
    expect(key.length, 36);

    var called = 0;
    final debouncer = Debouncer(const Duration(milliseconds: 10))
      ..run(() => called++);
    await Future<void>.delayed(const Duration(milliseconds: 30));
    expect(called, 1);
    debouncer
      ..run(() => called++)
      ..dispose();

    const page = PagedResult<String>(items: ['a'], totalCount: 1);
    expect(page.items, ['a']);
    expect(page.hasMore, isFalse);
    const ex = AppException('msg', code: 'E', statusCode: 400);
    expect(ex.toString(), contains('E'));
  });

  test(
      'Logging, monitoring sinks, observers, config, storage, and problem details',
      () async {
    final logger = PlatformLogger(sinks: const [ConsoleLogSink()]);
    final monSink = ConsoleMonitoringSink(logger);
    await monSink.recordError('err', StackTrace.current);
    await monSink.recordEvent(
      MonitoringEvent(
        name: 'evt',
        severity: LogLevel.info,
        timestampUtc: DateTime.utc(2026, 12, 27),
      ),
    );
    monSink
      ..addBreadcrumb('crumb')
      ..setUserId('u1');

    final blocObserver = PlatformBlocObserver(logger: logger);
    expect(blocObserver, isNotNull);

    final vault = InMemorySecureStorageVault();
    await vault.write('k', 'v');
    expect(await vault.read('k'), 'v');
    await vault.delete('k');
    expect(await vault.read('k'), isNull);

    final authCfg = AuthBuildConfig.fromEnvironment(
      oauthServerClientIdOverride: 'cid',
      isDebugBuild: false,
    );
    expect(authCfg.oauthServerClientId, 'cid');

    const policy = StoreCompliancePolicy(isWebPlatform: false);
    expect(policy.isStoreSafeMobile, isTrue);
    expect(policy.allowCommercialCheckoutUi, isFalse);

    const problem = ProblemDetails(
      title: 'Bad Request',
      status: 400,
      detail: 'Invalid field',
    );
    expect(ProblemDetails.fromJson(problem.toJson()).status, 400);

    final meta = TokenMetadata(
      token: 'tok',
      expirationTime: DateTime.utc(2026, 12, 28),
    );
    expect(meta.token, 'tok');

    final payload = MediaPayload(
      bytes: Uint8List.fromList(utf8.encode('hi')),
      fileName: 'hi.txt',
      mimeType: 'text/plain',
    );
    expect(payload.fileName, 'hi.txt');

    final retry = ResourceSyncingRetryInterceptor(
      dio: Dio(),
      tokenRefresher: _FakeTokenRefresher(),
    );
    expect(retry.maxRetries, 1);

    final routeDef = PlatformRouteDefinition(
      path: '/x',
      name: 'x',
      pageBuilder: (_, __) => const SizedBox.shrink(),
    );
    expect(routeDef.path, '/x');
  });

  testWidgets('DeferredRouteGate and StartupInteractiveMarker render cleanly',
      (tester) async {
    final tracker = StartupPerformanceTracker();
    await tester.pumpWidget(
      MaterialApp(
        home: StartupInteractiveMarker(
          tracker: tracker,
          label: 'home_ready',
          child: DeferredRouteGate(
            loader: () async {},
            builder: (_) => const Text('Deferred Loaded'),
          ),
        ),
      ),
    );
    await tester.pumpAndSettle();
    expect(find.text('Deferred Loaded'), findsOneWidget);
  });
}
