import '../../../../core.dart';

import '../entities/payment_entities.dart';

/// Per-gateway HTTPS host allow-list.
///
/// Leading `*.` matches subdomains **ONLY** (never apex domains like `vnpayment.vn`
/// and never suffix spoofs like `vnpayment.vn.evil.test`).
///
class GatewayAllowList {
  /// Creates a [GatewayAllowList].
  const GatewayAllowList({required this.allowedHosts});

  /// Exact hostnames or leading `*.` subdomain wildcard patterns.
  final Set<String> allowedHosts;

  /// Returns `true` when [host] matches an allow-listed exact host or subdomain pattern.
  bool matches(String host) {
    final normalized = host.trim().toLowerCase();
    if (normalized.isEmpty) return false;
    for (final rawPattern in allowedHosts) {
      final pattern = rawPattern.trim().toLowerCase();
      if (pattern.startsWith('*.')) {
        final suffix = pattern.substring(1); // includes leading '.'
        if (normalized.endsWith(suffix) && normalized.length > suffix.length) {
          return true;
        }
      } else if (normalized == pattern) {
        return true;
      }
    }
    return false;
  }
}

/// Validates hosted Web gateway redirect URLs prior to top-level launch.
///
/// Enforces `https://`, zero `userinfo`, and host membership in [GatewayAllowList].
///
abstract final class GatewayRedirectValidator {
  /// Returns a validated HTTPS [Uri], or `null` when untrusted or malformed.
  static Uri? validate(String? rawUrl, GatewayAllowList allowList) {
    if (rawUrl == null) return null;
    final trimmed = rawUrl.trim();
    if (trimmed.isEmpty) return null;
    final uri = Uri.tryParse(trimmed);
    if (uri == null || !uri.hasScheme || uri.host.isEmpty) return null;
    if (uri.scheme.toLowerCase() != 'https') return null;
    if (uri.userInfo.isNotEmpty) return null;
    if (!allowList.matches(uri.host)) return null;
    return uri;
  }
}

/// Backend-agnostic Web payment gateway adapter contract.
///
abstract interface class WebPaymentGatewayAdapter {
  /// Unique provider identifier matching order records.
  String get providerId;

  /// Display name shown on checkout UI.
  String get displayName;

  /// Per-gateway HTTPS redirect host allow-list.
  GatewayAllowList get redirectAllowList;

  /// Parses `order.rawGatewayPayload` into a validated [PaymentInstruction].
  Future<Result<PaymentInstruction, PaymentFailure>> initiateCheckout(
    PaymentOrder order,
  );
}

/// Extensible registry of Web payment gateway adapters.
///
class PaymentGatewayRegistry {
  final Map<String, WebPaymentGatewayAdapter> _adapters =
      <String, WebPaymentGatewayAdapter>{};

  /// Registers or replaces an adapter keyed by [WebPaymentGatewayAdapter.providerId].
  void register(WebPaymentGatewayAdapter adapter) {
    _adapters[adapter.providerId] = adapter;
  }

  /// Looks up a registered adapter by [providerId].
  WebPaymentGatewayAdapter? find(String providerId) => _adapters[providerId];

  /// Immutable list of all registered adapters.
  List<WebPaymentGatewayAdapter> get all =>
      List<WebPaymentGatewayAdapter>.unmodifiable(_adapters.values);
}

/// Backend-agnostic payment repository port.
///
abstract interface class PaymentRepository {
  /// Requests a server-authoritative checkout quote.
  Future<Result<OrderQuote, PaymentFailure>> createQuote({
    required String itemId,
    required int quantity,
    required String providerId,
    required String currencyCode,
  });

  /// Creates an order with idempotency key and captured consent snapshot.
  Future<Result<PaymentOrder, PaymentFailure>> createOrder({
    required OrderQuote quote,
    required String idempotencyKey,
    required TermsConsentSnapshot termsConsent,
    B2bInvoiceInfo? b2bInvoice,
  });

  /// Fetches authoritative order status from the server.
  Future<Result<PaymentOrder, PaymentFailure>> getOrderStatus(String orderId);

  /// Fetches paginated order history.
  Future<Result<List<PaymentOrder>, PaymentFailure>> getOrderHistory({
    int page = 1,
    int pageSize = 20,
  });

  /// Cancels a `pendingPayment` order when permitted by host policy.
  Future<Result<PaymentOrder, PaymentFailure>> cancelPendingOrder(
    String orderId,
  );

  /// Streams real-time order status updates.
  Stream<PaymentOrder> watchOrderStatus(String orderId);
}
