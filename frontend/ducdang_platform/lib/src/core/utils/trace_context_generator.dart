import 'dart:math';

import 'package:meta/meta.dart';

/// W3C Trace Context value object (`00-<traceId>-<spanId>-01`).
///
@immutable
class TraceContext {
  /// Creates a [TraceContext].
  const TraceContext({
    required this.traceId,
    required this.spanId,
    this.traceFlags = '01',
  });

  /// 32-character lowercase hex trace identifier.
  final String traceId;

  /// 16-character lowercase hex span identifier.
  final String spanId;

  /// 2-character hex W3C trace flags (defaults to sampled `'01'`).
  final String traceFlags;

  /// Formats this context as a W3C `traceparent` header value.
  String toTraceParent() => '00-$traceId-$spanId-$traceFlags';
}

/// Generates W3C `traceparent` values and correlation IDs.
///
abstract final class TraceContextGenerator {
  static final Random _random = Random.secure();

  /// Generates a sampled W3C [TraceContext].
  static TraceContext generate() => TraceContext(
        traceId: _randomHex(16),
        spanId: _randomHex(8),
      );

  /// Generates a fresh lowercase hex correlation ID (32 characters).
  static String generateCorrelationId() => _randomHex(16);

  static String _randomHex(int byteLength) {
    final buffer = StringBuffer();
    for (var i = 0; i < byteLength; i++) {
      buffer.write(_random.nextInt(256).toRadixString(16).padLeft(2, '0'));
    }
    return buffer.toString();
  }
}
