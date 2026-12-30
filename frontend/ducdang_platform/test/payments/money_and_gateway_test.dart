import 'package:ducdang_platform/payments.dart';
import 'package:flutter_test/flutter_test.dart';

void main() {
  group('Money exact integer arithmetic (Review Focus #1)', () {
    test('parses VND, USD, and USDT scales without double math', () {
      final vnd = Money.parseDecimalString('999999999', currencyCode: 'VND');
      expect(vnd.minorUnits, 999999999);
      expect(vnd.scale, 0);
      expect(vnd.toDecimalString(), '999999999');

      final usd = Money.parseDecimalString('12.34', currencyCode: 'USD');
      expect(usd.minorUnits, 1234);
      expect(
        (usd + Money.parseDecimalString('0.66', currencyCode: 'USD'))
            .toDecimalString(),
        '13.00',
      );

      final usdt = Money.parseDecimalString('5.50', currencyCode: 'USDT');
      expect(usdt.minorUnits, 550);
    });

    test(
        'rejects excess precision, scientific notation, whitespace, and currency mismatch',
        () {
      expect(
        () => Money.parseDecimalString('1.234', currencyCode: 'USD'),
        throwsFormatException,
      );
      expect(
        () => Money.parseDecimalString('1e5', currencyCode: 'VND'),
        throwsFormatException,
      );
      expect(
        () => Money.parseDecimalString(' 10.00', currencyCode: 'USD'),
        throwsFormatException,
      );
      expect(
        () => Money.parseDecimalString('', currencyCode: 'USD'),
        throwsFormatException,
      );
      expect(
        () =>
            Money.parseDecimalString('10', currencyCode: 'USD') +
            Money.parseDecimalString('10', currencyCode: 'VND'),
        throwsArgumentError,
      );
    });
  });

  group('GatewayRedirectValidator (Review Focus #2)', () {
    const vnpay = GatewayAllowList(allowedHosts: {'*.vnpayment.vn'});
    const stripe = GatewayAllowList(allowedHosts: {'checkout.stripe.com'});
    const sepay = GatewayAllowList(allowedHosts: {'*.sepay.vn'});

    test('allows valid hosted HTTPS URLs and blocks attacks', () {
      expect(
        GatewayRedirectValidator.validate(
          'https://sandbox.vnpayment.vn/pay',
          vnpay,
        ),
        isNotNull,
      );
      expect(
        GatewayRedirectValidator.validate(
          'https://checkout.stripe.com/c/pay',
          stripe,
        ),
        isNotNull,
      );
      expect(
        GatewayRedirectValidator.validate('https://qr.sepay.vn/x', sepay),
        isNotNull,
      );

      expect(
        GatewayRedirectValidator.validate(
          'http://sandbox.vnpayment.vn/pay',
          vnpay,
        ),
        isNull,
      );
      expect(
        GatewayRedirectValidator.validate('javascript:alert(1)', vnpay),
        isNull,
      );
      expect(
        GatewayRedirectValidator.validate(
          'https://vnpayment.vn@evil.test/pay',
          vnpay,
        ),
        isNull,
      );
      expect(
        GatewayRedirectValidator.validate(
          'https://vnpayment.vn.evil.test/pay',
          vnpay,
        ),
        isNull,
      );
      expect(
        GatewayRedirectValidator.validate('https://vnpayment.vn/pay', vnpay),
        isNull,
      );
    });
  });

  group('SePayGatewayAdapter dual-mode', () {
    PaymentOrder orderWith(Map<String, Object?> payload) {
      final now = DateTime.utc(2026, 12, 27);
      final zero = Money.zero(currencyCode: 'VND');
      return PaymentOrder(
        orderId: 'o1',
        orderNumber: 1,
        paymentMemo: 'PAY1',
        userId: 'u1',
        packageId: 'p1',
        packageTitle: 'Starter',
        quote: OrderQuote(
          quoteId: 'q1',
          itemId: 'p1',
          quantity: 1,
          unitPrice: zero,
          subtotal: zero,
          discount: zero,
          taxAmount: zero,
          feeAmount: zero,
          totalPayable: zero,
          expiresAtUtc: now,
        ),
        providerId: 'SePay',
        status: PaymentOrderStatus.pendingPayment,
        rawGatewayPayload: payload,
        createdAtUtc: now,
        expiresAtUtc: now,
      );
    }

    test(
        'returns hostedRedirect when checkoutUrl present and directQr when qrPayload present',
        () async {
      const adapter = SePayGatewayAdapter();
      final hosted = await adapter.initiateCheckout(
        orderWith({'checkoutUrl': 'https://pay.sepay.vn/checkout/1'}),
      );
      expect(hosted.valueOrNull?.kind, PaymentInstructionKind.hostedRedirect);

      final qr = await adapter.initiateCheckout(
        orderWith({'qrPayload': '000201010212'}),
      );
      expect(qr.valueOrNull?.kind, PaymentInstructionKind.directQr);
    });
  });
}
