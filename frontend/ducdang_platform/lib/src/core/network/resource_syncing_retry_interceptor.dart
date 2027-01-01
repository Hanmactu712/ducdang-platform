import 'package:dio/dio.dart';

import 'session_lifecycle_notifier.dart';
import 'token_refresher.dart';

/// Bounded retry interceptor refreshing once on `401` and retrying idempotent
/// GET/HEAD requests on transient `503`/`504` responses.
///
class ResourceSyncingRetryInterceptor extends Interceptor {
  /// Creates a [ResourceSyncingRetryInterceptor].
  ResourceSyncingRetryInterceptor({
    required this.dio,
    required this.tokenRefresher,
    this.freshnessStore,
    this.maxRetries = 1,
  });

  /// Owning Dio client used to replay retried requests.
  final Dio dio;

  /// Token refresher invoked once on `401`.
  final TokenRefresher tokenRefresher;

  /// Optional freshness store notified after successful write mutations.
  final SyncFreshnessStore? freshnessStore;

  /// Maximum retry attempts per request.
  final int maxRetries;

  static const String _retriedKey = '_platform_retried';

  @override
  void onResponse(
    Response<dynamic> response,
    ResponseInterceptorHandler handler,
  ) {
    final method = response.requestOptions.method.toUpperCase();
    if (method != 'GET' && method != 'HEAD' && method != 'OPTIONS') {
      freshnessStore?.recordMutation();
    }
    handler.next(response);
  }

  @override
  Future<void> onError(
    DioException err,
    ErrorInterceptorHandler handler,
  ) async {
    final status = err.response?.statusCode;
    final options = err.requestOptions;
    final attempts = (options.extra[_retriedKey] as int?) ?? 0;

    if (status == 401 && attempts < 1) {
      final freshToken = await tokenRefresher.getFreshToken(forceRefresh: true);
      if (freshToken != null && freshToken.isNotEmpty) {
        options.extra[_retriedKey] = attempts + 1;
        options.headers['Authorization'] = 'Bearer $freshToken';
        try {
          final response = await dio.fetch<dynamic>(options);
          handler.resolve(response);
          return;
        } on DioException catch (retryErr) {
          handler.next(retryErr);
          return;
        }
      }
    }

    final isTransient = status == 503 || status == 504;
    final isSafeMethod =
        options.method.toUpperCase() == 'GET' ||
        options.method.toUpperCase() == 'HEAD';
    if (isTransient && isSafeMethod && attempts < maxRetries) {
      options.extra[_retriedKey] = attempts + 1;
      try {
        final response = await dio.fetch<dynamic>(options);
        handler.resolve(response);
        return;
      } on DioException catch (retryErr) {
        handler.next(retryErr);
        return;
      }
    }

    handler.next(err);
  }
}
