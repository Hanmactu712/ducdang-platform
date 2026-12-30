import 'dart:async';

import '../../utils/trace_context_generator.dart';
import '../connectivity_restored_monitor.dart';
import '../secure_transport_policy.dart';
import '../token_refresher.dart';

/// Unified GraphQL HTTP & WebSocket client wrapper injecting Bearer auth, W3C
/// `traceparent`, `X-Correlation-Id`, and `X-Client-Platform` headers, and
/// coordinating WS reconnects on connectivity restore.
///
class PlatformGraphQlClient {
  /// Creates a [PlatformGraphQlClient], validating HTTPS/WSS in non-debug builds.
  PlatformGraphQlClient({
    required String httpEndpoint,
    required this.tokenRefresher,
    required this.clientPlatform,
    String? wsEndpoint,
    ConnectivityRestoredMonitor? connectivityMonitor,
    bool? isDebugBuild,
  })  : httpEndpoint = SecureTransportPolicy.validateUrl(
          httpEndpoint,
          name: 'graphqlHttpEndpoint',
          isDebugBuild: isDebugBuild,
          allowWebSocket: false,
        ),
        wsEndpoint = wsEndpoint != null
            ? SecureTransportPolicy.validateUrl(
                wsEndpoint,
                name: 'graphqlWsEndpoint',
                isDebugBuild: isDebugBuild,
              )
            : null,
        _connectivityMonitor = connectivityMonitor {
    _connectivitySub = _connectivityMonitor?.onRestored.listen((_) {
      unawaited(triggerReconnect());
    });
  }

  /// Validated GraphQL HTTP endpoint URL.
  final String httpEndpoint;

  /// Optional validated GraphQL WebSocket endpoint URL.
  final String? wsEndpoint;

  /// Token refresher supplying fresh Bearer tokens.
  final TokenRefresher tokenRefresher;

  /// Client platform header value.
  final String clientPlatform;

  final ConnectivityRestoredMonitor? _connectivityMonitor;
  StreamSubscription<void>? _connectivitySub;
  final StreamController<int> _reconnectController =
      StreamController<int>.broadcast();
  int _reconnectCount = 0;

  /// Number of reconnect signals emitted since creation.
  int get reconnectCount => _reconnectCount;

  /// Stream firing whenever a WebSocket reconnect is requested.
  Stream<int> get onReconnect => _reconnectController.stream;

  /// Builds standard authenticated and traced headers for outbound GraphQL calls.
  Future<Map<String, String>> buildRequestHeaders() async {
    final token = await tokenRefresher.getFreshToken();
    final trace = TraceContextGenerator.generate();
    final correlationId = TraceContextGenerator.generateCorrelationId();
    return <String, String>{
      if (token != null && token.isNotEmpty) 'Authorization': 'Bearer $token',
      'traceparent': trace.toTraceParent(),
      'X-Correlation-Id': correlationId,
      'X-Client-Platform': clientPlatform,
    };
  }

  /// Signals downstream WebSocket links to reconnect cleanly.
  Future<void> triggerReconnect() async {
    _reconnectCount++;
    if (!_reconnectController.isClosed) {
      _reconnectController.add(_reconnectCount);
    }
  }

  /// Releases connectivity listeners and reconnect streams.
  Future<void> dispose() async {
    await _connectivitySub?.cancel();
    await _reconnectController.close();
  }
}
