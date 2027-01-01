import 'package:dio/dio.dart';

import '../logging/platform_logger.dart';
import '../utils/trace_context_generator.dart';

/// Dio interceptor attaching W3C `traceparent` and `X-Correlation-Id` headers.
///
class TelemetryInterceptor extends Interceptor {
  /// Creates a [TelemetryInterceptor].
  TelemetryInterceptor({this.logger});

  /// Optional structured logger receiving sanitized request diagnostics.
  final PlatformLogger? logger;

  @override
  void onRequest(RequestOptions options, RequestInterceptorHandler handler) {
    final trace = TraceContextGenerator.generate();
    final correlationId =
        options.headers['X-Correlation-Id']?.toString() ??
        TraceContextGenerator.generateCorrelationId();
    options.headers['traceparent'] ??= trace.toTraceParent();
    options.headers['X-Correlation-Id'] = correlationId;
    logger?.trace(
      'HTTP ${options.method} ${options.path}',
      attributes: <String, Object?>{
        'method': options.method,
        'path': options.path,
        'correlationId': correlationId,
        'traceId': trace.traceId,
      },
    );
    handler.next(options);
  }

  @override
  void onError(DioException err, ErrorInterceptorHandler handler) {
    logger?.warning(
      'HTTP error ${err.requestOptions.method} ${err.requestOptions.path}',
      attributes: <String, Object?>{
        'statusCode': err.response?.statusCode,
        'correlationId': err.requestOptions.headers['X-Correlation-Id'],
        'type': err.type.name,
      },
    );
    handler.next(err);
  }
}
