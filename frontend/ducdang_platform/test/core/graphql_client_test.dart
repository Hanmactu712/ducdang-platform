import 'package:ducdang_platform/core.dart';
import 'package:flutter_test/flutter_test.dart';

class _FakeTokenRefresher implements TokenRefresher {
  @override
  Future<String?> getFreshToken({bool forceRefresh = false}) async => 'tok-gql';

  @override
  Future<void> clearTokenCache() async {}
}

void main() {
  group('PlatformGraphQlClient & PlatformGraphQlException', () {
    test('builds auth/trace/correlation/platform headers', () async {
      final client = PlatformGraphQlClient(
        httpEndpoint: 'https://read.example.com/graphql',
        wsEndpoint: 'wss://read.example.com/graphql',
        tokenRefresher: _FakeTokenRefresher(),
        clientPlatform: 'WEB_CHECKOUT',
        isDebugBuild: false,
      );

      final headers = await client.buildRequestHeaders();
      expect(headers['Authorization'], 'Bearer tok-gql');
      expect(headers['traceparent'], startsWith('00-'));
      expect(headers['X-Correlation-Id'], isNotEmpty);
      expect(headers['X-Client-Platform'], 'WEB_CHECKOUT');
      expect(client.reconnectCount, 0);
      await client.triggerReconnect();
      expect(client.reconnectCount, 1);
      await client.dispose();
    });

    test('maps GraphQL error payload into PlatformGraphQlException', () {
      const ex = PlatformGraphQlException(
        message: 'Forbidden',
        errorCode: 'FORBIDDEN',
        correlationId: 'corr-1',
      );
      expect(ex.errorCode, 'FORBIDDEN');
      expect(ex.toString(), contains('FORBIDDEN'));
    });
  });
}
