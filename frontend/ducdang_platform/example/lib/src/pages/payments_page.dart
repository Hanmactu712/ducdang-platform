import 'package:ducdang_platform/ducdang_platform.dart';
import 'package:flutter_bloc/flutter_bloc.dart';
import 'package:go_router/go_router.dart';
import 'package:material_ui/material_ui.dart';

import '../showcase_services.dart';
import '../widgets/showcase_section.dart';

/// Showcases `payments.dart`: exact integer [Money], badges, QR panel, B2B fields,
/// consent checkbox, IAP disclosure, gateway validation, and sandbox checkout flows.
class PaymentsPage extends StatefulWidget {
  /// Creates a [PaymentsPage].
  const new({required this.services, super.key});

  /// Shared sandbox services.
  final ShowcaseServices services;

  @override
  State<PaymentsPage> createState() => _PaymentsPageState();
}

class _PaymentsPageState extends State<PaymentsPage> {
  int _vndAmount = 199000;
  int _usdCents = 1999;
  bool _termsAccepted = false;
  B2bInvoiceInfo? _b2bInfo;
  final TextEditingController _gatewayUrlController = TextEditingController(
    text: 'https://sandbox.vnpayment.vn/paymentv2/vpcpay.html',
  );
  List<PaymentOrder> _orders = const <PaymentOrder>[];

  @override
  void initState() {
    super.initState();
    _refreshOrders();
  }

  @override
  void dispose() {
    _gatewayUrlController.dispose();
    super.dispose();
  }

  Future<void> _refreshOrders() async {
    final result = await widget.services.paymentRepository.getOrderHistory();
    result.when(
      ok: (orders) {
        if (!mounted) return;
        setState(() => _orders = orders);
      },
      error: (_) {},
    );
  }

  @override
  Widget build(BuildContext context) {
    final vnd = Money(minorUnits: _vndAmount, currencyCode: 'VND', scale: 0);
    final usd = Money(minorUnits: _usdCents, currencyCode: 'USD', scale: 2);
    final validatedGateway = GatewayRedirectValidator.validate(
      _gatewayUrlController.text,
      const GatewayAllowList(
        allowedHosts: <String>{
          '*.vnpayment.vn',
          '*.sepay.vn',
          'checkout.stripe.com',
        },
      ),
    );
    final demoInstruction = PaymentInstruction.directQr(
      qrPayload: '00020101021238570010A000000727-PAY1001',
      bankName: 'Sandbox Bank (VietQR)',
      accountNumber: '0123456789',
      accountHolder: 'DUCDANG SANDBOX CO',
      transferMemo: 'PAY1001',
      expiresAtUtc: DateTime.utc(2027, 1, 1, 23, 59),
    );

    return CanonicalConstrainedFeed(
      maxWidth: 1080,
      children: [
        // 1. Money & MoneyText
        ShowcaseSection(
          title: 'Exact Integer Money & MoneyText',
          subtitle: 'Zero floating-point rounding drift across VND (scale=0) and USD (scale=2).',
          barrelTag: 'payments.dart',
          child: Column(
            crossAxisAlignment: CrossAxisAlignment.start,
            children: [
              Wrap(
                spacing: PlatformSpacing.xl,
                runSpacing: PlatformSpacing.sm,
                crossAxisAlignment: WrapCrossAlignment.center,
                children: [
                  Column(
                    crossAxisAlignment: CrossAxisAlignment.start,
                    children: [
                      const Text('VND (scale 0)'),
                      MoneyText(
                        money: vnd,
                        style: Theme.of(context).textTheme.headlineSmall,
                      ),
                    ],
                  ),
                  Column(
                    crossAxisAlignment: CrossAxisAlignment.start,
                    children: [
                      const Text('USD (scale 2)'),
                      MoneyText(
                        money: usd,
                        style: Theme.of(context).textTheme.headlineSmall,
                      ),
                    ],
                  ),
                ],
              ),
              const SizedBox(height: PlatformSpacing.sm),
              Wrap(
                spacing: PlatformSpacing.sm,
                runSpacing: PlatformSpacing.sm,
                children: [
                  PlatformButton(
                    label: '+50,000 VND',
                    variant: PlatformButtonVariant.secondary,
                    onPressed: () => setState(() => _vndAmount += 50000),
                  ),
                  PlatformButton(
                    label: '+5.00 USD',
                    variant: PlatformButtonVariant.secondary,
                    onPressed: () => setState(() => _usdCents += 500),
                  ),
                  PlatformButton(
                    label: 'Reset',
                    variant: PlatformButtonVariant.text,
                    onPressed: () => setState(() {
                      _vndAmount = 199000;
                      _usdCents = 1999;
                    }),
                  ),
                ],
              ),
            ],
          ),
        ),
        const SizedBox(height: PlatformSpacing.lg),

        // 2. OrderStatusBadge Gallery
        ShowcaseSection(
          title: 'OrderStatusBadge Gallery',
          subtitle: 'All PaymentOrderStatus lifecycle states.',
          barrelTag: 'payments.dart',
          child: Wrap(
            spacing: PlatformSpacing.sm,
            runSpacing: PlatformSpacing.sm,
            children: [
              for (final status in PaymentOrderStatus.values)
                OrderStatusBadge(status: status),
            ],
          ),
        ),
        const SizedBox(height: PlatformSpacing.lg),

        // 3. Checkout Flow & Full-Screen Views
        ShowcaseSection(
          title: 'Sandbox Checkout, Orders, Receipt & IAP Views (6)',
          subtitle:
              'Launch interactive payment screens backed by SandboxPaymentRepository '
              'and SandboxIapStoreAdapter.',
          barrelTag: 'payments.dart',
          child: BlocBuilder<CheckoutCubit, CheckoutState>(
            builder: (context, checkoutState) {
              return Column(
                crossAxisAlignment: CrossAxisAlignment.start,
                children: [
                  Wrap(
                    spacing: PlatformSpacing.sm,
                    runSpacing: PlatformSpacing.sm,
                    children: [
                      PlatformButton(
                        label: 'CheckoutFlowView',
                        icon: Icons.shopping_cart_checkout,
                        onPressed: () => context.push('/preview/checkout'),
                      ),
                      PlatformButton(
                        label: 'IapStoreView',
                        variant: PlatformButtonVariant.secondary,
                        icon: Icons.storefront_outlined,
                        onPressed: () => context.push('/preview/iap'),
                      ),
                      PlatformButton(
                        label: 'OrderHistoryView',
                        variant: PlatformButtonVariant.secondary,
                        icon: Icons.receipt_long_outlined,
                        onPressed: () async {
                          await _refreshOrders();
                          if (context.mounted) {
                            await context.push('/preview/orders');
                          }
                        },
                      ),
                      if (checkoutState.order != null)
                        PlatformButton(
                          label: 'OrderReceiptView',
                          variant: PlatformButtonVariant.secondary,
                          onPressed: () => context.push('/preview/receipt'),
                        ),
                      if (checkoutState.order != null &&
                          checkoutState.order!.status ==
                              PaymentOrderStatus.pendingPayment)
                        PlatformButton(
                          label: 'Simulate Fulfilled',
                          variant: PlatformButtonVariant.text,
                          onPressed: () async {
                            widget.services.paymentRepository.simulateFulfilled(
                              checkoutState.order!.orderId,
                            );
                            await widget.services.orderTrackingCubit
                                .loadAndWatch(checkoutState.order!.orderId);
                            await _refreshOrders();
                            if (context.mounted) {
                              PlatformSnackBar.show(
                                context,
                                'Order ${checkoutState.order!.orderId} fulfilled.',
                              );
                            }
                          },
                        ),
                    ],
                  ),
                  const SizedBox(height: PlatformSpacing.sm),
                  ShowcaseKeyValue(
                    label: 'Active Status',
                    value: checkoutState.status.name,
                    monospace: true,
                  ),
                  ShowcaseKeyValue(
                    label: 'Sandbox Orders',
                    value: '${_orders.length}',
                    monospace: true,
                  ),
                ],
              );
            },
          ),
        ),
        const SizedBox(height: PlatformSpacing.lg),

        // 4. Individual Payment Widgets
        ShowcaseSection(
          title: 'Payment Widgets (Direct QR, B2B Fields, Consent, IAP Disclosure)',
          subtitle:
              'Inline usage examples of every payments presentation widget.',
          barrelTag: 'payments.dart',
          child: Column(
            crossAxisAlignment: CrossAxisAlignment.stretch,
            children: [
              DirectQrPaymentPanel(
                instruction: demoInstruction,
                onCopyReference: (value) async => PlatformSnackBar.show(
                  context,
                  'Copied transfer memo $value',
                ),
              ),
              const SizedBox(height: PlatformSpacing.md),
              const Divider(),
              const SizedBox(height: PlatformSpacing.md),
              B2bInvoiceFields(
                onChanged: (info) => setState(() => _b2bInfo = info),
              ),
              if (_b2bInfo != null) ...[
                const SizedBox(height: PlatformSpacing.xs),
                ShowcaseKeyValue(
                  label: 'B2B MST Valid',
                  value: '${_b2bInfo!.isValidTaxCode}',
                  monospace: true,
                ),
              ],
              const SizedBox(height: PlatformSpacing.md),
              TermsConsentCheckbox(
                value: _termsAccepted,
                onChanged: (v) => setState(() => _termsAccepted = v),
              ),
              const SizedBox(height: PlatformSpacing.md),
              IapSubscriptionDisclosure(
                disclosureText:
                    r'Auto-renews monthly at $9.99 until cancelled at least 24 hours '
                    'before renewal. Manage anytime in your store settings.',
                managementUrl: Uri.parse(
                  'https://apps.apple.com/account/subscriptions',
                ),
                onManageSubscription: () => PlatformSnackBar.show(
                  context,
                  'Manage subscription link tapped (sandbox).',
                ),
              ),
            ],
          ),
        ),
        const SizedBox(height: PlatformSpacing.lg),

        // 5. GatewayRedirectValidator
        ShowcaseSection(
          title: 'GatewayRedirectValidator',
          subtitle: 'Allows exact or *.subdomain HTTPS URLs; rejects apex spoofs & HTTP.',
          barrelTag: 'payments.dart',
          child: Column(
            crossAxisAlignment: CrossAxisAlignment.start,
            children: [
              PlatformTextField(
                label: 'Gateway Checkout URL',
                controller: _gatewayUrlController,
                onChanged: (_) => setState(() {}),
              ),
              const SizedBox(height: PlatformSpacing.sm),
              PlatformBanner(
                tone: validatedGateway != null
                    ? PlatformBannerTone.success
                    : PlatformBannerTone.danger,
                message: validatedGateway != null
                    ? 'TRUSTED GATEWAY: $validatedGateway'
                    : 'REJECTED: Untrusted host, HTTP scheme, or userinfo present.',
              ),
            ],
          ),
        ),
      ],
    );
  }
}
