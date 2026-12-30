import 'dart:async';
import 'dart:convert';

import 'package:dio/dio.dart';

import '../logging/platform_logger.dart';
import 'auth_interceptor.dart';
import 'resource_syncing_retry_interceptor.dart';
import 'secure_transport_policy.dart';
import 'session_lifecycle_notifier.dart';
import 'sse_event.dart';
import 'telemetry_interceptor.dart';
import 'token_refresher.dart';

/// Unified REST & SSE client injecting Bearer auth, W3C `traceparent`,
/// `X-Correlation-Id`, `X-Client-Platform`, and `Idempotency-Key`.
///
class ApiClient {
  /// Creates an [ApiClient] validating HTTPS transport for [baseUrl].
  ApiClient({
    required String baseUrl,
    required TokenRefresher tokenRefresher,
    required String clientPlatform,
    PlatformLogger? logger,
    SyncFreshnessStore? freshnessStore,
    Duration connectTimeout = const Duration(seconds: 15),
    Duration receiveTimeout = const Duration(seconds: 30),
    bool? isDebugBuild,
  }) : _dio = Dio(
          BaseOptions(
            baseUrl: SecureTransportPolicy.validateUrl(
              baseUrl,
              name: 'apiBaseUrl',
              isDebugBuild: isDebugBuild,
              allowWebSocket: false,
            ),
            connectTimeout: connectTimeout,
            receiveTimeout: receiveTimeout,
          ),
        ) {
    _dio.interceptors.addAll([
      AuthInterceptor(
        tokenRefresher: tokenRefresher,
        clientPlatform: clientPlatform,
      ),
      TelemetryInterceptor(logger: logger),
      ResourceSyncingRetryInterceptor(
        dio: _dio,
        tokenRefresher: tokenRefresher,
        freshnessStore: freshnessStore,
      ),
    ]);
  }

  final Dio _dio;

  /// Underlying [Dio] instance for advanced configuration or test adapters.
  Dio get dio => _dio;

  /// Performs an HTTP GET request.
  Future<Response<T>> get<T>(
    String path, {
    Map<String, dynamic>? queryParameters,
    CancelToken? cancelToken,
  }) =>
      _dio.get<T>(
        path,
        queryParameters: queryParameters,
        cancelToken: cancelToken,
      );

  /// Performs an HTTP POST request with optional [idempotencyKey].
  Future<Response<T>> post<T>(
    String path, {
    Object? data,
    String? idempotencyKey,
    CancelToken? cancelToken,
  }) =>
      _dio.post<T>(
        path,
        data: data,
        options: idempotencyKey != null
            ? Options(headers: {'Idempotency-Key': idempotencyKey})
            : null,
        cancelToken: cancelToken,
      );

  /// Performs an HTTP PUT request with optional [idempotencyKey].
  Future<Response<T>> put<T>(
    String path, {
    Object? data,
    String? idempotencyKey,
    CancelToken? cancelToken,
  }) =>
      _dio.put<T>(
        path,
        data: data,
        options: idempotencyKey != null
            ? Options(headers: {'Idempotency-Key': idempotencyKey})
            : null,
        cancelToken: cancelToken,
      );

  /// Performs an HTTP DELETE request.
  Future<Response<T>> delete<T>(
    String path, {
    Object? data,
    CancelToken? cancelToken,
  }) =>
      _dio.delete<T>(
        path,
        data: data,
        cancelToken: cancelToken,
      );

  /// Opens an SSE stream and yields parsed [SseEvent] items until completion
  /// or [cancelToken] cancellation.
  Stream<SseEvent> streamSse(
    String path, {
    Object? body,
    CancelToken? cancelToken,
  }) async* {
    final response = await _dio.post<ResponseBody>(
      path,
      data: body,
      options: Options(
        responseType: ResponseType.stream,
        headers: const <String, Object>{'Accept': 'text/event-stream'},
      ),
      cancelToken: cancelToken,
    );

    final stream = response.data?.stream;
    if (stream == null) return;

    String? currentEvent;
    String? currentId;
    final dataLines = <String>[];

    final lines = stream
        .cast<List<int>>()
        .transform(utf8.decoder)
        .transform(const LineSplitter());

    await for (final line in lines) {
      if (cancelToken?.isCancelled ?? false) break;
      if (line.isEmpty) {
        if (dataLines.isNotEmpty) {
          yield SseEvent(
            event: currentEvent,
            id: currentId,
            data: dataLines.join('\n'),
          );
          currentEvent = null;
          currentId = null;
          dataLines.clear();
        }
        continue;
      }
      if (line.startsWith(':')) continue;
      if (line.startsWith('event:')) {
        currentEvent = line.substring(6).trim();
      } else if (line.startsWith('id:')) {
        currentId = line.substring(3).trim();
      } else if (line.startsWith('data:')) {
        dataLines.add(line.substring(5).trimLeft());
      }
    }

    if (dataLines.isNotEmpty) {
      yield SseEvent(
        event: currentEvent,
        id: currentId,
        data: dataLines.join('\n'),
      );
    }
  }
}
