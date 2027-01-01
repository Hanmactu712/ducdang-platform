import 'dart:convert';
import 'dart:typed_data';

import 'package:dio/dio.dart';
import 'package:ducdang_platform/core.dart';
import 'package:flutter_test/flutter_test.dart';

class _FakeTokenRefresher implements TokenRefresher {
  _FakeTokenRefresher(this.token);
  final String token;

  @override
  Future<String?> getFreshToken({bool forceRefresh = false}) async => token;

  @override
  Future<void> clearTokenCache() async {}
}

class _StubAdapter implements HttpClientAdapter {
  _StubAdapter(this.handler);
  final Future<ResponseBody> Function(RequestOptions options) handler;

  @override
  void close({bool force = false}) {}

  @override
  Future<ResponseBody> fetch(
    RequestOptions options,
    Stream<Uint8List>? requestStream,
    Future<void>? cancelFuture,
  ) => handler(options);
}

void main() {
  group('ApiClient interceptors & SSE', () {
    test('injects Bearer, traceparent, X-Correlation-Id, X-Client-Platform, Idempotency-Key', () async {
      RequestOptions? captured;
      final client = ApiClient(
        baseUrl: 'https://api.example.com',
        tokenRefresher: _FakeTokenRefresher('jwt-token-1'),
        clientPlatform: 'WEB_CHECKOUT',
        isDebugBuild: false,
      );
      client.dio.httpClientAdapter = _StubAdapter((options) async {
        captured = options;
        return ResponseBody.fromString(
          '{"ok":true}',
          200,
          headers: {
            Headers.contentTypeHeader: ['application/json'],
          },
        );
      });

      final res = await client.post<Map<String, dynamic>>(
        '/orders',
        data: {'item': 'pro'},
        idempotencyKey: 'idem-123',
      );
      expect(res.data?['ok'], isTrue);
      expect(captured?.headers['Authorization'], 'Bearer jwt-token-1');
      expect(captured?.headers['traceparent'], startsWith('00-'));
      expect(captured?.headers['X-Correlation-Id'], isNotEmpty);
      expect(captured?.headers['X-Client-Platform'], 'WEB_CHECKOUT');
      expect(captured?.headers['Idempotency-Key'], 'idem-123');
    });

    test('rejects cleartext http:// in release mode', () {
      expect(
        () => ApiClient(
          baseUrl: 'http://api.example.com',
          tokenRefresher: _FakeTokenRefresher('t'),
          clientPlatform: 'WEB_CHECKOUT',
          isDebugBuild: false,
        ),
        throwsA(isA<SecureTransportConfigurationException>()),
      );
    });

    test('parses SSE stream events', () async {
      final client = ApiClient(
        baseUrl: 'https://api.example.com',
        tokenRefresher: _FakeTokenRefresher('jwt'),
        clientPlatform: 'WEB_CHECKOUT',
        isDebugBuild: false,
      );
      client.dio.httpClientAdapter = _StubAdapter((_) async {
        const sse = 'event: delta\ndata: hello\n\ndata: world\n\n';
        return ResponseBody.fromBytes(
          utf8.encode(sse),
          200,
          headers: {
            Headers.contentTypeHeader: ['text/event-stream'],
          },
        );
      });

      final events = await client.streamSse('/stream').toList();
      expect(events.length, 2);
      expect(events.first.event, 'delta');
      expect(events.first.data, 'hello');
      expect(events.last.data, 'world');
    });

    test(
      'maps RFC 7807 ProblemDetails and SyncFreshnessStore waits cleanly',
      () async {
        final details = ProblemDetails.fromJson(const {
          'title': 'Bad Request',
          'status': 400,
          'errorCode': 'VALIDATION_ERROR',
          'detail': 'Invalid input',
        });
        expect(details.errorCode, 'VALIDATION_ERROR');
        expect(details.status, 400);

        final store = SyncFreshnessStore()..recordMutation();
        await store.waitIfStale(const Duration(milliseconds: 5));
        expect(store.lastMutationUtc, isNotNull);
      },
    );
  });
}
