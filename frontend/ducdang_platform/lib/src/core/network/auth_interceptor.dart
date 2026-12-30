import 'package:dio/dio.dart';

import 'token_refresher.dart';

/// Dio interceptor injecting `Authorization: Bearer <token>` and `X-Client-Platform`.
///
class AuthInterceptor extends Interceptor {
  /// Creates an [AuthInterceptor].
  AuthInterceptor({
    required this.tokenRefresher,
    required this.clientPlatform,
  });

  /// Source supplying fresh bearer tokens.
  final TokenRefresher tokenRefresher;

  /// Client platform header value (`WEB_CHECKOUT`, `COMPANION_SYNC_ONLY`, etc.).
  final String clientPlatform;

  @override
  Future<void> onRequest(
    RequestOptions options,
    RequestInterceptorHandler handler,
  ) async {
    options.headers['X-Client-Platform'] = clientPlatform;
    final token = await tokenRefresher.getFreshToken();
    if (token != null && token.isNotEmpty) {
      options.headers['Authorization'] = 'Bearer $token';
    }
    handler.next(options);
  }
}
