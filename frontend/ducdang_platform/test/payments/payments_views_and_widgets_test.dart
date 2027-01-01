import 'package:ducdang_platform/payments.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:material_ui/material_ui.dart';

void main() {
  final sampleQuote = OrderQuote(
    quoteId: 'q1',
    itemId: 'pro',
    quantity: 1,
    unitPrice: Money.parseDecimalString('99000', currencyCode: 'VND'),
    subtotal: Money.parseDecimalString('99000', currencyCode: 'VND'),
    discount: Money.zero(currencyCode: 'VND'),
    taxAmount: Money.zero(currencyCode: 'VND'),
    feeAmount: Money.zero(currencyCode: 'VND'),
    totalPayable: Money.parseDecimalString('99000', currencyCode: 'VND'),
    expiresAtUtc: DateTime.utc(2026, 12, 28),
  );

  testWidgets(
    'CheckoutFlowView, OrderReviewStepView, B2bInvoiceFields, TermsConsentCheckbox work',
    (tester) async {
      var accepted = false;
      B2bInvoiceInfo? invoice;
      var submitted = false;

      await tester.pumpWidget(
        MaterialApp(
          home: Scaffold(
            body: SingleChildScrollView(
              child: CheckoutFlowView(
                state: CheckoutState(quote: sampleQuote),
                enableB2bInvoice: true,
                onTermsChanged: (v) => accepted = v,
                onB2bInvoiceChanged: (info) => invoice = info,
                onSubmit: () => submitted = true,
                onEditOrder: () {},
                onCopyReference: (_) async {},
              ),
            ),
          ),
        ),
      );
      expect(find.text('Review your order'), findsOneWidget);
      expect(find.text('99000 VND'), findsWidgets);
      await tester.enterText(find.byType(TextField).first, '0123456789');
      expect(invoice?.taxCode, '0123456789');
      await tester.tap(find.byType(CheckboxListTile));
      expect(accepted, isTrue);
      await tester.tap(find.text('Place order'));
      expect(submitted, isTrue);

      // Direct QR instruction view
      final qrOrder = PaymentOrder(
        orderId: 'o1',
        orderNumber: 1001,
        paymentMemo: 'MEMO-1',
        userId: 'u1',
        packageId: 'pro',
        packageTitle: 'Pro',
        quote: sampleQuote,
        providerId: 'SePay',
        status: PaymentOrderStatus.pendingPayment,
        createdAtUtc: DateTime.utc(2026, 12, 27),
        expiresAtUtc: DateTime.utc(2026, 12, 28),
      );
      await tester.pumpWidget(
        MaterialApp(
          home: Scaffold(
            body: SingleChildScrollView(
              child: CheckoutFlowView(
                state: CheckoutState(
                  quote: sampleQuote,
                  order: qrOrder,
                  instruction: PaymentInstruction.directQr(
                    qrPayload: '000201010212',
                    bankName: 'VCB',
                    accountHolder: 'ACME',
                    accountNumber: '123456',
                    transferMemo: 'MEMO-1',
                    expiresAtUtc: DateTime.utc(2026, 12, 28),
                  ),
                ),
                onTermsChanged: (_) {},
                onSubmit: () {},
                onCopyReference: (_) async {},
              ),
            ),
          ),
        ),
      );
      expect(find.text('Bank: VCB'), findsOneWidget);
      expect(find.text('123456'), findsOneWidget);

      // Hosted redirect instruction view
      await tester.pumpWidget(
        MaterialApp(
          home: Scaffold(
            body: PaymentInstructionsView(
              instruction: PaymentInstruction.hostedRedirect(
                checkoutUrl: Uri.parse('https://checkout.stripe.com/c/pay/123'),
                expiresAtUtc: DateTime.utc(2026, 12, 28),
              ),
              onOpenHostedCheckout: (_) {},
              onCancelOrder: () {},
              onCopyReference: (_) async {},
            ),
          ),
        ),
      );
      expect(find.text('Proceed to payment'), findsOneWidget);
      expect(find.text('Cancel order'), findsOneWidget);
    },
  );

  testWidgets(
    'OrderStatusBadge covers all 10 statuses, OrderHistoryView, and IapSubscriptionDisclosure',
    (tester) async {
      final orders = [
        for (var i = 0; i < PaymentOrderStatus.values.length; i++)
          PaymentOrder(
            orderId: 'o-$i',
            orderNumber: 1000 + i,
            paymentMemo: 'M-$i',
            userId: 'u1',
            packageId: 'pro',
            packageTitle: 'Plan $i',
            quote: sampleQuote,
            providerId: 'SePay',
            status: PaymentOrderStatus.values[i],
            createdAtUtc: DateTime.utc(2026, 12, 27),
            expiresAtUtc: DateTime.utc(2026, 12, 28),
          ),
      ];

      await tester.pumpWidget(
        MaterialApp(
          home: Scaffold(
            body: Column(
              children: [
                Expanded(
                  child: OrderHistoryView(
                    orders: orders,
                    onSelectOrder: (_) {},
                  ),
                ),
                IapSubscriptionDisclosure(
                  disclosureText: 'Renews automatically.',
                  managementUrl: Uri.parse(
                    'https://apps.apple.com/account/subscriptions',
                  ),
                  onManageSubscription: () {},
                ),
              ],
            ),
          ),
        ),
      );
      expect(find.byType(OrderStatusBadge), findsWidgets);
      expect(find.text('Renews automatically.'), findsOneWidget);
      expect(find.text('Manage subscription'), findsOneWidget);
    },
  );
}
