import 'dart:async';

import '../../../../core.dart';

import '../../domain/entities/iap_entities.dart';
import '../../domain/entities/money.dart';
import '../../domain/entities/payment_entities.dart';
import '../../domain/services/gateway_and_repository.dart';

/// Deterministic in-memory [PaymentRepository] for the standalone sample app & tests.
///
class SandboxPaymentRepository implements PaymentRepository {
  /// Creates a [SandboxPaymentRepository].
  SandboxPaymentRepository({ClockProvider clock = defaultSystemClock})
      : _clock = clock;

  final ClockProvider _clock;
  final Map<String, PaymentOrder> _orders = <String, PaymentOrder>{};
  final Map<String, String> _idempotencyToOrderId = <String, String>{};
  final StreamController<PaymentOrder> _updates =
      StreamController<PaymentOrder>.broadcast();
  int _nextNumber = 1001;

  @override
  Future<Result<OrderQuote, PaymentFailure>> createQuote({
    required String itemId,
    required int quantity,
    required String providerId,
    required String currencyCode,
  }) async {
    final unitMinor = currencyCode.toUpperCase() == 'VND' ? 99000 : 999;
    final unit = Money(
      minorUnits: unitMinor,
      currencyCode: currencyCode.toUpperCase(),
      scale: Money.defaultCurrencyScales[currencyCode.toUpperCase()] ?? 2,
    );
    final subtotal = Money(
      minorUnits: unitMinor * quantity,
      currencyCode: unit.currencyCode,
      scale: unit.scale,
    );
    final zero =
        Money.zero(currencyCode: unit.currencyCode, scaleOverride: unit.scale);
    return Result.ok(
      OrderQuote(
        quoteId: 'qt-$_nextNumber',
        itemId: itemId,
        quantity: quantity,
        unitPrice: unit,
        subtotal: subtotal,
        discount: zero,
        taxAmount: zero,
        feeAmount: zero,
        totalPayable: subtotal,
        expiresAtUtc: _clock().add(const Duration(minutes: 15)),
      ),
    );
  }

  @override
  Future<Result<PaymentOrder, PaymentFailure>> createOrder({
    required OrderQuote quote,
    required String idempotencyKey,
    required TermsConsentSnapshot termsConsent,
    B2bInvoiceInfo? b2bInvoice,
  }) async {
    if (!termsConsent.accepted) {
      return const Result.error(
        PaymentFailure(
          code: 'CONSENT_REQUIRED',
          message: 'You must accept the terms before submitting an order.',
        ),
      );
    }
    final existingId = _idempotencyToOrderId[idempotencyKey];
    if (existingId != null && _orders.containsKey(existingId)) {
      return Result.ok(_orders[existingId]!);
    }

    final number = _nextNumber++;
    final orderId = 'ord-$number';
    final now = _clock();
    final order = PaymentOrder(
      orderId: orderId,
      orderNumber: number,
      paymentMemo: 'PAY$number',
      userId: 'sandbox-user',
      packageId: quote.itemId,
      packageTitle: 'Starter Plan (${quote.itemId})',
      quote: quote,
      providerId: 'SePay',
      status: PaymentOrderStatus.pendingPayment,
      rawGatewayPayload: <String, Object?>{
        'qrPayload': '00020101021238570010A000000727-PAY$number',
        'bankName': 'Sandbox Bank',
        'accountNumber': '0123456789',
        'accountHolder': 'SANDBOX CO',
        'transferMemo': 'PAY$number',
      },
      b2bInvoice: b2bInvoice,
      consent: termsConsent,
      canCancel: true,
      createdAtUtc: now,
      expiresAtUtc: now.add(const Duration(minutes: 15)),
    );
    _idempotencyToOrderId[idempotencyKey] = orderId;
    _orders[orderId] = order;
    _updates.add(order);
    return Result.ok(order);
  }

  @override
  Future<Result<PaymentOrder, PaymentFailure>> getOrderStatus(
    String orderId,
  ) async {
    final order = _orders[orderId];
    if (order == null) {
      return const Result.error(
        PaymentFailure(code: 'ORDER_NOT_FOUND', message: 'Order not found.'),
      );
    }
    return Result.ok(order);
  }

  @override
  Future<Result<List<PaymentOrder>, PaymentFailure>> getOrderHistory({
    int page = 1,
    int pageSize = 20,
  }) async =>
      Result.ok(List<PaymentOrder>.unmodifiable(_orders.values));

  @override
  Future<Result<PaymentOrder, PaymentFailure>> cancelPendingOrder(
    String orderId,
  ) async {
    final existing = _orders[orderId];
    if (existing == null ||
        existing.status != PaymentOrderStatus.pendingPayment) {
      return const Result.error(
        PaymentFailure(
          code: 'ORDER_NOT_CANCELLABLE',
          message: 'Only pendingPayment orders can be cancelled.',
        ),
      );
    }
    final cancelled = PaymentOrder(
      orderId: existing.orderId,
      orderNumber: existing.orderNumber,
      paymentMemo: existing.paymentMemo,
      userId: existing.userId,
      packageId: existing.packageId,
      packageTitle: existing.packageTitle,
      quote: existing.quote,
      providerId: existing.providerId,
      status: PaymentOrderStatus.cancelled,
      createdAtUtc: existing.createdAtUtc,
      expiresAtUtc: existing.expiresAtUtc,
      b2bInvoice: existing.b2bInvoice,
      consent: existing.consent,
    );
    _orders[orderId] = cancelled;
    _updates.add(cancelled);
    return Result.ok(cancelled);
  }

  @override
  Stream<PaymentOrder> watchOrderStatus(String orderId) =>
      _updates.stream.where((o) => o.orderId == orderId);

  /// Simulates authoritative backend settlement in sandbox mode.
  void simulateFulfilled(String orderId) {
    final existing = _orders[orderId];
    if (existing == null) return;
    final fulfilled = PaymentOrder(
      orderId: existing.orderId,
      orderNumber: existing.orderNumber,
      paymentMemo: existing.paymentMemo,
      userId: existing.userId,
      packageId: existing.packageId,
      packageTitle: existing.packageTitle,
      quote: existing.quote,
      actualPaidAmount: existing.quote.totalPayable,
      providerId: existing.providerId,
      status: PaymentOrderStatus.fulfilled,
      createdAtUtc: existing.createdAtUtc,
      expiresAtUtc: existing.expiresAtUtc,
      fulfilledAtUtc: _clock(),
      b2bInvoice: existing.b2bInvoice,
      consent: existing.consent,
      gatewayTransactionId: 'TXN-${existing.orderNumber}',
    );
    _orders[orderId] = fulfilled;
    _updates.add(fulfilled);
  }

  /// Disposes stream resources.
  Future<void> dispose() => _updates.close();
}

/// Sandbox [IapStoreAdapter] and [IapReceiptVerificationPort] for sample & tests.
class SandboxIapStoreAdapter
    implements IapStoreAdapter, IapReceiptVerificationPort {
  final StreamController<IapPurchaseReceipt> _purchases =
      StreamController<IapPurchaseReceipt>.broadcast();

  @override
  Future<bool> isAvailable() async => true;

  @override
  Future<Result<List<IapStoreProduct>, PaymentFailure>> loadProducts(
    Set<String> productIds,
  ) async =>
      Result.ok([
        IapStoreProduct(
          productId: productIds.isNotEmpty ? productIds.first : 'pro_monthly',
          title: 'Pro Monthly (Sandbox)',
          description: 'Sandbox auto-renewing subscription.',
          productType: IapProductType.subscription,
          localizedPriceDisplay: r'$9.99',
          currencyCode: 'USD',
          billingPeriod: 'month',
          autoRenewalDisclosure:
              'Auto-renews monthly until cancelled at least 24 hours before renewal.',
          managementUrl:
              Uri.parse('https://apps.apple.com/account/subscriptions'),
        ),
      ]);

  @override
  Future<Result<void, PaymentFailure>> buyProduct(
    IapStoreProduct product,
  ) async {
    _purchases.add(
      IapPurchaseReceipt(
        platform: IapStorePlatform.appStore,
        productId: product.productId,
        transactionId: 'sbx-txn-1',
        verificationData: 'sandbox-receipt',
        status: IapPurchaseState.purchased,
      ),
    );
    return const Result.ok(null);
  }

  @override
  Future<Result<void, PaymentFailure>> restorePurchases() async =>
      const Result.ok(null);

  @override
  Stream<IapPurchaseReceipt> watchPurchaseUpdates() => _purchases.stream;

  @override
  Future<Result<IapVerificationResult, PaymentFailure>> verifyReceipt(
    IapPurchaseReceipt receipt,
  ) async =>
      const Result.ok(
        IapVerificationResult(
          outcome: IapVerificationOutcome.verified,
          orderId: 'iap-ord-1',
        ),
      );

  /// Disposes stream resources.
  Future<void> dispose() => _purchases.close();
}
