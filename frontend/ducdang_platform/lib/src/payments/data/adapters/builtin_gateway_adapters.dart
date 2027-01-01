import '../../../../core.dart';

import '../../domain/entities/payment_entities.dart';
import '../../domain/services/gateway_and_repository.dart';

/// Built-in VNPay hosted-redirect gateway adapter (`*.vnpayment.vn`).
///
class VnPayGatewayAdapter implements WebPaymentGatewayAdapter {
  /// Creates a [VnPayGatewayAdapter].
  const VnPayGatewayAdapter();

  @override
  String get providerId => 'VNPay';

  @override
  String get displayName => 'VNPay';

  @override
  GatewayAllowList get redirectAllowList =>
      const GatewayAllowList(allowedHosts: {'*.vnpayment.vn'});

  @override
  Future<Result<PaymentInstruction, PaymentFailure>> initiateCheckout(
    PaymentOrder order,
  ) async {
    final rawUrl = order.rawGatewayPayload['checkoutUrl'] as String?;
    final validated = GatewayRedirectValidator.validate(
      rawUrl,
      redirectAllowList,
    );
    if (validated == null) {
      return const Result.error(
        PaymentFailure(
          code: 'UNTRUSTED_REDIRECT_URL',
          message: 'VNPay checkout URL failed HTTPS allow-list validation.',
        ),
      );
    }
    return Result.ok(
      PaymentInstruction.hostedRedirect(
        checkoutUrl: validated,
        expiresAtUtc: order.expiresAtUtc,
      ),
    );
  }
}

/// Built-in dual-mode SePay gateway adapter (`*.sepay.vn`).
///
/// Returns [PaymentInstruction.hostedRedirect] when `checkoutUrl` is present,
/// or [PaymentInstruction.directQr] when `qrPayload` is present.
///
class SePayGatewayAdapter implements WebPaymentGatewayAdapter {
  /// Creates a [SePayGatewayAdapter].
  const SePayGatewayAdapter();

  @override
  String get providerId => 'SePay';

  @override
  String get displayName => 'SePay (VietQR / Hosted)';

  @override
  GatewayAllowList get redirectAllowList =>
      const GatewayAllowList(allowedHosts: {'*.sepay.vn'});

  @override
  Future<Result<PaymentInstruction, PaymentFailure>> initiateCheckout(
    PaymentOrder order,
  ) async {
    final payload = order.rawGatewayPayload;
    final rawUrl = payload['checkoutUrl'] as String?;
    if (rawUrl != null && rawUrl.trim().isNotEmpty) {
      final validated = GatewayRedirectValidator.validate(
        rawUrl,
        redirectAllowList,
      );
      if (validated == null) {
        return const Result.error(
          PaymentFailure(
            code: 'UNTRUSTED_REDIRECT_URL',
            message: 'SePay checkout URL failed HTTPS allow-list validation.',
          ),
        );
      }
      return Result.ok(
        PaymentInstruction.hostedRedirect(
          checkoutUrl: validated,
          expiresAtUtc: order.expiresAtUtc,
        ),
      );
    }

    final qr = payload['qrPayload'] as String?;
    if (qr != null && qr.trim().isNotEmpty) {
      return Result.ok(
        PaymentInstruction.directQr(
          qrPayload: qr,
          bankName: payload['bankName'] as String?,
          accountNumber: payload['accountNumber'] as String?,
          accountHolder: payload['accountHolder'] as String?,
          transferMemo:
              (payload['transferMemo'] as String?) ?? order.paymentMemo,
          expiresAtUtc: order.expiresAtUtc,
        ),
      );
    }

    return const Result.error(
      PaymentFailure(
        code: 'MISSING_GATEWAY_INSTRUCTION',
        message: 'SePay payload contained neither checkoutUrl nor qrPayload.',
      ),
    );
  }
}

/// Built-in Stripe hosted-checkout adapter with configurable [providerId]
/// (default `'Stripe'`; e.g. `'StripeOrMoR'`).
///
class StripeGatewayAdapter implements WebPaymentGatewayAdapter {
  /// Creates a [StripeGatewayAdapter].
  const StripeGatewayAdapter({
    this.providerId = 'Stripe',
    this.displayName = 'Stripe',
  });

  @override
  final String providerId;

  @override
  final String displayName;

  @override
  GatewayAllowList get redirectAllowList =>
      const GatewayAllowList(allowedHosts: {'checkout.stripe.com'});

  @override
  Future<Result<PaymentInstruction, PaymentFailure>> initiateCheckout(
    PaymentOrder order,
  ) async {
    final rawUrl = order.rawGatewayPayload['checkoutUrl'] as String?;
    final validated = GatewayRedirectValidator.validate(
      rawUrl,
      redirectAllowList,
    );
    if (validated == null) {
      return const Result.error(
        PaymentFailure(
          code: 'UNTRUSTED_REDIRECT_URL',
          message: 'Stripe checkout URL failed HTTPS allow-list validation.',
        ),
      );
    }
    return Result.ok(
      PaymentInstruction.hostedRedirect(
        checkoutUrl: validated,
        expiresAtUtc: order.expiresAtUtc,
      ),
    );
  }
}
