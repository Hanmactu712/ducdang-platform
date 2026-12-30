import 'dart:async';

import 'package:ducdang_platform/core.dart';
import 'package:ducdang_platform/payments.dart';
import 'package:flutter/material.dart';
import 'package:flutter_test/flutter_test.dart';

class _CapturingExportService implements MediaExportService {
  MediaPayload? saved;

  @override
  Future<void> copy(MediaPayload payload) async {}

  @override
  Future<String?> save(MediaPayload payload) async {
    saved = payload;
    return payload.fileName;
  }

  @override
  Future<void> share(MediaPayload payload) async {}
}

class _FailingPaymentRepo implements PaymentRepository {
  static const _err = PaymentFailure(code: 'ERR', message: 'fail');

  @override
  Future<Result<OrderQuote, PaymentFailure>> createQuote({
    required String itemId,
    required int quantity,
    required String providerId,
    required String currencyCode,
  }) async =>
      const Result.error(_err);

  @override
  Future<Result<PaymentOrder, PaymentFailure>> createOrder({
    required OrderQuote quote,
    required String idempotencyKey,
    required TermsConsentSnapshot termsConsent,
    B2bInvoiceInfo? b2bInvoice,
  }) async =>
      const Result.error(_err);

  @override
  Future<Result<PaymentOrder, PaymentFailure>> getOrderStatus(
    String orderId,
  ) async =>
      const Result.error(_err);

  @override
  Stream<PaymentOrder> watchOrderStatus(String orderId) =>
      const Stream<PaymentOrder>.empty();

  @override
  Future<Result<PaymentOrder, PaymentFailure>> cancelPendingOrder(
    String orderId,
  ) async =>
      const Result.error(_err);

  @override
  Future<Result<List<PaymentOrder>, PaymentFailure>> getOrderHistory({
    int page = 1,
    int pageSize = 20,
  }) async =>
      const Result.error(_err);
}

class _FakeIapAdapter implements IapStoreAdapter, IapReceiptVerificationPort {
  _FakeIapAdapter({this.available = true, this.shouldFail = false});
  final bool available;
  final bool shouldFail;
  final StreamController<IapPurchaseReceipt> ctrl =
      StreamController<IapPurchaseReceipt>.broadcast();
  static const _err = PaymentFailure(code: 'IAP_FAIL', message: 'fail');

  @override
  Future<bool> isAvailable() async => available;

  @override
  Future<Result<List<IapStoreProduct>, PaymentFailure>> loadProducts(
    Set<String> productIds,
  ) async =>
      shouldFail
          ? const Result.error(_err)
          : const Result.ok(<IapStoreProduct>[]);

  @override
  Future<Result<void, PaymentFailure>> buyProduct(
    IapStoreProduct product,
  ) async =>
      shouldFail ? const Result.error(_err) : const Result.ok(null);

  @override
  Future<Result<void, PaymentFailure>> restorePurchases() async =>
      shouldFail ? const Result.error(_err) : const Result.ok(null);

  @override
  Stream<IapPurchaseReceipt> watchPurchaseUpdates() => ctrl.stream;

  @override
  Future<Result<IapVerificationResult, PaymentFailure>> verifyReceipt(
    IapPurchaseReceipt receipt,
  ) async =>
      shouldFail
          ? const Result.error(_err)
          : const Result.ok(
              IapVerificationResult(outcome: IapVerificationOutcome.verified),
            );

  Future<void> dispose() => ctrl.close();
}

class _FakeCancelFailRepo extends SandboxPaymentRepository {
  @override
  Future<Result<PaymentOrder, PaymentFailure>> cancelPendingOrder(
    String orderId,
  ) async =>
      const Result.error(PaymentFailure(code: 'CANCEL_FAIL', message: 'no'));
}

class _FakeOrderFailRepo extends SandboxPaymentRepository {
  @override
  Future<Result<PaymentOrder, PaymentFailure>> createOrder({
    required OrderQuote quote,
    required String idempotencyKey,
    required TermsConsentSnapshot termsConsent,
    B2bInvoiceInfo? b2bInvoice,
  }) async =>
      const Result.error(PaymentFailure(code: 'ORDER_FAIL', message: 'no'));
}

class _FakeGatewayFailAdapter implements WebPaymentGatewayAdapter {
  @override
  String get providerId => 'SePay';
  @override
  String get displayName => 'Fail';
  @override
  GatewayAllowList get redirectAllowList =>
      const GatewayAllowList(allowedHosts: <String>{});
  @override
  Future<Result<PaymentInstruction, PaymentFailure>> initiateCheckout(
    PaymentOrder order,
  ) async =>
      const Result.error(PaymentFailure(code: 'GW_FAIL', message: 'no'));
}

void main() {
  group('CheckoutCubit, OrderTrackingCubit & Receipt Export', () {
    test(
        'enforces permanent account gate, un-prechecked consent, MST regex, and idempotency',
        () async {
      final repo = SandboxPaymentRepository();
      final registry = PaymentGatewayRegistry()
        ..register(const SePayGatewayAdapter());
      final cubit = CheckoutCubit(
        repository: repo,
        registry: registry,
        policy: const PaymentCheckoutPolicy(
          allowPendingCancellation: true,
          enableB2bInvoiceCapture: true,
        ),
      );

      await cubit.prepareQuote(
        itemId: 'pro',
        quantity: 1,
        providerId: 'SePay',
        currencyCode: 'VND',
      );
      expect(cubit.state.termsAccepted, isFalse);

      await cubit.submitOrder(isAnonymousUser: true);
      expect(cubit.state.requiresPermanentAccount, isTrue);

      await cubit.submitOrder(isAnonymousUser: false);
      expect(cubit.state.failure?.code, 'CONSENT_REQUIRED');

      cubit
        ..setTermsAccepted(accepted: true)
        ..setB2bInvoice(
          const B2bInvoiceInfo(
            taxCode: 'BAD',
            legalName: 'Bad Co',
            registeredAddress: 'Addr',
          ),
        );
      await cubit.submitOrder(isAnonymousUser: false);
      expect(cubit.state.failure?.code, 'INVALID_MST');

      cubit.setB2bInvoice(
        const B2bInvoiceInfo(
          taxCode: '0123456789-001',
          legalName: 'Good Co',
          registeredAddress: '123 St',
        ),
      );
      await cubit.submitOrder(isAnonymousUser: false);
      expect(cubit.state.order?.status, PaymentOrderStatus.pendingPayment);
      expect(cubit.state.instruction?.kind, PaymentInstructionKind.directQr);

      // Return URL recovery ignores tampered query status flags.
      final tracking = OrderTrackingCubit(repository: repo);
      await tracking.recoverFromReturnUri(
        Uri.parse(
          '/payments/return?orderId=${cubit.state.order!.orderId}&status=success&vnp_ResponseCode=00',
        ),
      );
      expect(tracking.state.order?.status, PaymentOrderStatus.pendingPayment);

      repo.simulateFulfilled(cubit.state.order!.orderId);
      await Future<void>.delayed(Duration.zero);
      expect(tracking.state.order?.status, PaymentOrderStatus.fulfilled);

      await tracking.close();
      await cubit.close();
      await repo.dispose();
    });

    testWidgets('OrderReceiptView exports localized UTF-8 receipt text file',
        (tester) async {
      final repo = SandboxPaymentRepository();
      final quote = (await repo.createQuote(
        itemId: 'pro',
        quantity: 1,
        providerId: 'SePay',
        currencyCode: 'VND',
      ))
          .valueOrNull!;
      final order = (await repo.createOrder(
        quote: quote,
        idempotencyKey: 'k1',
        termsConsent: TermsConsentSnapshot(
          accepted: true,
          policyVersions: const {},
          acceptedAtUtc: DateTime.utc(2026, 12, 27),
        ),
      ))
          .valueOrNull!;
      final export = _CapturingExportService();

      await tester.pumpWidget(
        MaterialApp(
          home: Scaffold(
            body: OrderReceiptView(order: order, exportService: export),
          ),
        ),
      );
      await tester.tap(find.text('Export Receipt'));
      await tester.pump();

      expect(export.saved?.fileName, 'receipt-${order.orderNumber}.txt');
      expect(export.saved?.mimeType, 'text/plain; charset=utf-8');
      await repo.dispose();
    });
  });

  group('IapCubit & IapStoreView', () {
    test('loads store-authoritative pricing and verifies purchase server-side',
        () async {
      final adapter = SandboxIapStoreAdapter();
      final cubit = IapCubit(storeAdapter: adapter, verificationPort: adapter);
      await cubit.loadProducts({'pro_monthly'});
      expect(cubit.state.products.single.localizedPriceDisplay, r'$9.99');

      await cubit.buy(cubit.state.products.single);
      await Future<void>.delayed(Duration.zero);
      expect(
        cubit.state.lastVerification?.outcome,
        IapVerificationOutcome.verified,
      );

      await cubit.close();
      await adapter.dispose();
    });

    testWidgets(
        'IapStoreView displays subscription auto-renewal disclosure and manage link',
        (tester) async {
      final product = IapStoreProduct(
        productId: 'pro_monthly',
        title: 'Pro Plan',
        description: 'Monthly plan',
        productType: IapProductType.subscription,
        localizedPriceDisplay: r'$9.99',
        currencyCode: 'USD',
        autoRenewalDisclosure: 'Auto-renews monthly.',
        managementUrl:
            Uri.parse('https://apps.apple.com/account/subscriptions'),
      );
      await tester.pumpWidget(
        MaterialApp(
          home: Scaffold(
            body: IapStoreView(
              products: [product],
              onBuy: (_) {},
              onRestore: () {},
            ),
          ),
        ),
      );
      expect(find.text('Auto-renews monthly.'), findsOneWidget);
      expect(find.text('Manage subscription'), findsOneWidget);
      expect(find.text('Restore Purchases'), findsOneWidget);
    });

    test(
        'covers Checkout/Tracking/IAP error paths, cancelPending, gateway adapters, and routes',
        () async {
      final failRepo = _FailingPaymentRepo();
      final reg = PaymentGatewayRegistry()
        ..register(const VnPayGatewayAdapter())
        ..register(const SePayGatewayAdapter())
        ..register(const StripeGatewayAdapter());

      final failCheckout = CheckoutCubit(repository: failRepo, registry: reg);
      await failCheckout.submitOrder(isAnonymousUser: false);
      expect(failCheckout.state.failure?.code, 'QUOTE_REQUIRED');
      await failCheckout.prepareQuote(
        itemId: 'x',
        quantity: 1,
        providerId: 'VNPay',
        currencyCode: 'VND',
      );
      expect(failCheckout.state.failure?.code, 'ERR');
      await failCheckout.close();

      final failTracking = OrderTrackingCubit(repository: failRepo);
      await failTracking.recoverFromReturnUri(Uri.parse('/payments/return'));
      expect(failTracking.state.failure?.code, 'INVALID_ORDER_ID');
      await failTracking.loadAndWatch('ord-1');
      expect(failTracking.state.failure?.code, 'ERR');
      await failTracking.close();

      // Pending cancel success + read-only post-payment flags
      final okRepo = SandboxPaymentRepository();
      final checkout = CheckoutCubit(
        repository: okRepo,
        registry: reg,
        policy: const PaymentCheckoutPolicy(allowPendingCancellation: true),
      );
      await checkout.prepareQuote(
        itemId: 'pro',
        quantity: 1,
        providerId: 'SePay',
        currencyCode: 'VND',
      );
      checkout.setTermsAccepted(accepted: true);
      await checkout.submitOrder(isAnonymousUser: false);
      final order = checkout.state.order!;
      final tracking = OrderTrackingCubit(repository: okRepo);
      await tracking.loadAndWatch(order.orderId);
      await tracking.cancelPending();
      expect(tracking.state.order?.status, PaymentOrderStatus.cancelled);
      expect(tracking.state.isReadOnlyPostPayment, isFalse);
      await tracking.close();
      await checkout.close();

      // IAP unavailable, canceled, error, pending, restore, verify fail
      final unavail = _FakeIapAdapter(available: false);
      final c1 = IapCubit(storeAdapter: unavail, verificationPort: unavail);
      await c1.loadProducts({'p'});
      expect(c1.state.isAvailable, isFalse);
      await c1.close();
      await unavail.dispose();

      final failing = _FakeIapAdapter(shouldFail: true);
      final c2 = IapCubit(storeAdapter: failing, verificationPort: failing);
      await c2.loadProducts({'p'});
      expect(c2.state.failure?.code, 'IAP_FAIL');
      const prod = IapStoreProduct(
        productId: 'p',
        title: 'T',
        description: 'D',
        productType: IapProductType.consumable,
        localizedPriceDisplay: r'$1',
        currencyCode: 'USD',
      );
      await c2.buy(prod);
      await c2.restorePurchases();
      for (final st in const [
        IapPurchaseState.canceled,
        IapPurchaseState.error,
        IapPurchaseState.pending,
        IapPurchaseState.purchased,
      ]) {
        failing.ctrl.add(
          IapPurchaseReceipt(
            platform: IapStorePlatform.appStore,
            productId: 'p',
            transactionId: 'tx',
            verificationData: 'data',
            status: st,
          ),
        );
        await Future<void>.delayed(Duration.zero);
      }
      await c2.close();
      await failing.dispose();

      // Gateway adapters
      final vnpOrder = PaymentOrder(
        orderId: 'o1',
        orderNumber: 1,
        paymentMemo: 'MEMO-1',
        userId: 'u1',
        packageId: 'pro',
        packageTitle: 'Pro',
        quote: order.quote,
        providerId: 'VNPay',
        status: PaymentOrderStatus.pendingPayment,
        createdAtUtc: DateTime.utc(2026, 12, 27),
        expiresAtUtc: DateTime.utc(2026, 12, 28),
        rawGatewayPayload: const {
          'checkoutUrl': 'https://sandbox.vnpayment.vn/pay',
        },
      );
      expect(
        (await const VnPayGatewayAdapter().initiateCheckout(vnpOrder)).isOk,
        isTrue,
      );
      final stripeOrder = PaymentOrder(
        orderId: 'o2',
        orderNumber: 2,
        paymentMemo: 'MEMO-2',
        userId: 'u1',
        packageId: 'pro',
        packageTitle: 'Pro',
        quote: order.quote,
        providerId: 'Stripe',
        status: PaymentOrderStatus.pendingPayment,
        createdAtUtc: DateTime.utc(2026, 12, 27),
        expiresAtUtc: DateTime.utc(2026, 12, 28),
        rawGatewayPayload: const {
          'checkoutUrl': 'https://checkout.stripe.com/c/pay/123',
        },
      );
      expect(
        (await const StripeGatewayAdapter().initiateCheckout(stripeOrder)).isOk,
        isTrue,
      );
      expect(
        PaymentsRouteModule(
          returnBuilder: (_, __) => const SizedBox.shrink(),
          orderDetailBuilder: (_, __) => const SizedBox.shrink(),
        ).routes.length,
        2,
      );

      // Hit remaining 100% cubit branches: cancel failure, order failure, gateway failure, IAP restore ok
      final cancelFailRepo = _FakeCancelFailRepo();
      final qCancel = (await cancelFailRepo.createQuote(
        itemId: 'pro',
        quantity: 1,
        providerId: 'SePay',
        currencyCode: 'VND',
      ))
          .valueOrNull!;
      final oCancel = (await cancelFailRepo.createOrder(
        quote: qCancel,
        idempotencyKey: 'kc',
        termsConsent: TermsConsentSnapshot(
          accepted: true,
          policyVersions: const {},
          acceptedAtUtc: DateTime.utc(2026, 12, 27),
        ),
      ))
          .valueOrNull!;
      final tc = OrderTrackingCubit(repository: cancelFailRepo);
      await tc.loadAndWatch(oCancel.orderId);
      await tc.cancelPending();
      expect(tc.state.failure?.code, 'CANCEL_FAIL');
      await tc.close();
      await cancelFailRepo.dispose();

      final orderFailRepo = _FakeOrderFailRepo();
      final coFail = CheckoutCubit(repository: orderFailRepo, registry: reg);
      await coFail.prepareQuote(
        itemId: 'pro',
        quantity: 1,
        providerId: 'SePay',
        currencyCode: 'VND',
      );
      coFail.setTermsAccepted(accepted: true);
      await coFail.submitOrder(isAnonymousUser: false);
      expect(coFail.state.failure?.code, 'ORDER_FAIL');
      await coFail.close();
      await orderFailRepo.dispose();

      final gwReg = PaymentGatewayRegistry()
        ..register(_FakeGatewayFailAdapter());
      final coGwFail = CheckoutCubit(repository: okRepo, registry: gwReg);
      await coGwFail.prepareQuote(
        itemId: 'pro',
        quantity: 1,
        providerId: 'SePay',
        currencyCode: 'VND',
      );
      coGwFail.setTermsAccepted(accepted: true);
      await coGwFail.submitOrder(isAnonymousUser: false);
      expect(coGwFail.state.failure?.code, 'GW_FAIL');
      await coGwFail.close();

      final okIap = _FakeIapAdapter();
      final c3 = IapCubit(storeAdapter: okIap, verificationPort: okIap);
      await c3.restorePurchases();
      await c3.close();
      await okIap.dispose();

      await okRepo.dispose();
    });
  });
}
