import 'package:equatable/equatable.dart';
import 'package:meta/meta.dart';
import '../../../../compliance_vn.dart';

import 'money.dart';

/// Normalized order status lifecycle covering pre-submission review and all
/// 9 authoritative backend states.
///
enum PaymentOrderStatus {
  /// Pre-submission editable review step before calling `createOrder`.
  pendingReview,

  /// Awaiting payment confirmation from user/gateway.
  pendingPayment,

  /// Gateway processing / confirming settlement.
  processing,

  /// Verified & fulfilled by authoritative backend.
  fulfilled,

  /// Shortfall detected requiring manual review.
  underpaidRequiresReview,

  /// Payment window expired.
  expired,

  /// Cancelled by user or system.
  cancelled,

  /// Refunded (read-only post-payment UI).
  refunded,

  /// Disputed / chargeback (read-only post-payment UI).
  disputed,

  /// Rejected or failed payment attempt.
  failed,
}

/// Payment instruction delivery mode.
enum PaymentInstructionKind {
  /// Hosted Web checkout opened via top-level redirect or new tab (never iframe).
  hostedRedirect,

  /// Direct VietQR / bank transfer / on-chain deposit instructions.
  directQr,
}

/// Validated instruction returned by a gateway adapter.
///
@immutable
class PaymentInstruction extends Equatable {
  /// Creates a [PaymentInstruction].
  const PaymentInstruction({
    required this.kind,
    this.checkoutUrl,
    this.qrPayload,
    this.bankName,
    this.accountNumber,
    this.accountHolder,
    this.transferMemo,
    this.expiresAtUtc,
  });

  /// Creates a validated hosted redirect instruction.
  const PaymentInstruction.hostedRedirect({
    required Uri this.checkoutUrl,
    this.expiresAtUtc,
  })  : kind = PaymentInstructionKind.hostedRedirect,
        qrPayload = null,
        bankName = null,
        accountNumber = null,
        accountHolder = null,
        transferMemo = null;

  /// Creates a direct VietQR / transfer instruction.
  const PaymentInstruction.directQr({
    required String this.qrPayload,
    this.bankName,
    this.accountNumber,
    this.accountHolder,
    this.transferMemo,
    this.expiresAtUtc,
  })  : kind = PaymentInstructionKind.directQr,
        checkoutUrl = null;

  /// Delivery mechanism.
  final PaymentInstructionKind kind;

  /// Allow-list-validated HTTPS checkout URL (for [PaymentInstructionKind.hostedRedirect]).
  final Uri? checkoutUrl;

  /// QR payload text (for [PaymentInstructionKind.directQr]).
  final String? qrPayload;

  /// Optional receiving bank name.
  final String? bankName;

  /// Optional receiving account number.
  final String? accountNumber;

  /// Optional receiving account holder name.
  final String? accountHolder;

  /// Optional payment memo reference.
  final String? transferMemo;

  /// Optional UTC expiration timestamp.
  final DateTime? expiresAtUtc;

  @override
  List<Object?> get props => [
        kind,
        checkoutUrl,
        qrPayload,
        bankName,
        accountNumber,
        accountHolder,
        transferMemo,
        expiresAtUtc,
      ];
}

/// Optional B2B tax invoice information captured during generic core checkout.
///
/// Note: Region-specific e-invoicing UI is configured separately by the consuming application.
///
@immutable
class B2bInvoiceInfo extends Equatable {
  /// Creates a [B2bInvoiceInfo].
  const B2bInvoiceInfo({
    required this.taxCode,
    required this.legalName,
    required this.registeredAddress,
    this.recipientEmail,
  });

  /// Vietnamese tax code regex (`^\d{10}(-\d{3})?$`).
  static final RegExp mstPattern = RegExp(r'^\d{10}(-\d{3})?$');

  /// Enterprise tax code (`MST`).
  final String taxCode;

  /// Corporate legal name.
  final String legalName;

  /// Registered corporate address.
  final String registeredAddress;

  /// Optional invoice recipient email.
  final String? recipientEmail;

  /// Whether [taxCode] conforms to `^\d{10}(-\d{3})?$`.
  bool get isValidTaxCode => mstPattern.hasMatch(taxCode.trim());

  @override
  List<Object?> get props =>
      [taxCode, legalName, registeredAddress, recipientEmail];
}

/// Explicit un-prechecked MoIT terms consent snapshot captured before order submit.
///
@immutable
class TermsConsentSnapshot extends Equatable {
  /// Creates a [TermsConsentSnapshot].
  const TermsConsentSnapshot({
    required this.accepted,
    required this.policyVersions,
    required this.acceptedAtUtc,
  });

  /// Whether the user explicitly checked the consent box.
  final bool accepted;

  /// Policy document versions acknowledged at submission time.
  final Map<DisclosureType, String> policyVersions;

  /// UTC timestamp of acceptance.
  final DateTime acceptedAtUtc;

  @override
  List<Object?> get props => [accepted, policyVersions, acceptedAtUtc];
}

/// Server-authoritative Web checkout price quote.
///
@immutable
class OrderQuote extends Equatable {
  /// Creates an [OrderQuote].
  const OrderQuote({
    required this.quoteId,
    required this.itemId,
    required this.quantity,
    required this.unitPrice,
    required this.subtotal,
    required this.discount,
    required this.taxAmount,
    required this.feeAmount,
    required this.totalPayable,
    required this.expiresAtUtc,
  });

  /// Unique quote identifier.
  final String quoteId;

  /// Catalog item identifier.
  final String itemId;

  /// Requested item quantity.
  final int quantity;

  /// Unit price.
  final Money unitPrice;

  /// Subtotal before discounts, tax, and fees.
  final Money subtotal;

  /// Discount amount.
  final Money discount;

  /// VAT / tax amount.
  final Money taxAmount;

  /// Payment fee amount.
  final Money feeAmount;

  /// Server-authoritative final total payable.
  final Money totalPayable;

  /// Quote UTC expiration time.
  final DateTime expiresAtUtc;

  @override
  List<Object?> get props => [
        quoteId,
        itemId,
        quantity,
        unitPrice,
        subtotal,
        discount,
        taxAmount,
        feeAmount,
        totalPayable,
        expiresAtUtc,
      ];
}

/// Immutable payment order snapshot.
///
@immutable
class PaymentOrder extends Equatable {
  /// Creates a [PaymentOrder].
  const PaymentOrder({
    required this.orderId,
    required this.orderNumber,
    required this.paymentMemo,
    required this.userId,
    required this.packageId,
    required this.packageTitle,
    required this.quote,
    required this.providerId,
    required this.status,
    required this.createdAtUtc,
    required this.expiresAtUtc,
    this.actualPaidAmount,
    this.network,
    this.rawGatewayPayload = const <String, Object?>{},
    this.instruction,
    this.b2bInvoice,
    this.consent,
    this.canCancel = false,
    this.gatewayOrderRef,
    this.gatewayTransactionId,
    this.fulfilledAtUtc,
    this.refundedAtUtc,
  });

  /// Authoritative order identifier.
  final String orderId;

  /// Human-readable numeric order number.
  final int orderNumber;

  /// Unique payment reference / transfer memo.
  final String paymentMemo;

  /// Owning user identifier.
  final String userId;

  /// Purchased package/product identifier.
  final String packageId;

  /// Purchased package/product display title.
  final String packageTitle;

  /// Locked quote breakdown.
  final OrderQuote quote;

  /// Actual amount received by backend, if settled.
  final Money? actualPaidAmount;

  /// Gateway provider ID (`VNPay`, `SePay`, `Stripe`, etc.).
  final String providerId;

  /// Optional network qualifier (e.g. `TRC20`, `ERC20`).
  final String? network;

  /// Authoritative order status.
  final PaymentOrderStatus status;

  /// Raw gateway payload parsed by `WebPaymentGatewayAdapter.initiateCheckout`.
  final Map<String, Object?> rawGatewayPayload;

  /// Validated instruction produced by the gateway adapter.
  final PaymentInstruction? instruction;

  /// Optional captured B2B invoice info.
  final B2bInvoiceInfo? b2bInvoice;

  /// Captured MoIT terms consent snapshot.
  final TermsConsentSnapshot? consent;

  /// Whether user-initiated cancellation is currently allowed.
  final bool canCancel;

  /// Optional gateway order reference.
  final String? gatewayOrderRef;

  /// Optional gateway transaction reference.
  final String? gatewayTransactionId;

  /// UTC creation timestamp.
  final DateTime createdAtUtc;

  /// UTC expiration timestamp.
  final DateTime expiresAtUtc;

  /// UTC fulfillment timestamp, if fulfilled.
  final DateTime? fulfilledAtUtc;

  /// UTC refund timestamp, if refunded.
  final DateTime? refundedAtUtc;

  @override
  List<Object?> get props => [
        orderId,
        orderNumber,
        paymentMemo,
        userId,
        packageId,
        packageTitle,
        quote,
        actualPaidAmount,
        providerId,
        network,
        status,
        rawGatewayPayload,
        instruction,
        b2bInvoice,
        consent,
        canCancel,
        gatewayOrderRef,
        gatewayTransactionId,
        createdAtUtc,
        expiresAtUtc,
        fulfilledAtUtc,
        refundedAtUtc,
      ];
}

/// Checkout policy toggles controlling guest access, cancellation, and B2B fields.
///
class PaymentCheckoutPolicy {
  /// Creates a [PaymentCheckoutPolicy].
  const PaymentCheckoutPolicy({
    this.allowGuestCheckout = false,
    this.allowPendingCancellation = false,
    this.enableB2bInvoiceCapture = false,
  });

  /// Defaults to `false` (permanent account required before order creation).
  final bool allowGuestCheckout;

  /// Enables user-initiated cancel controls on `pendingPayment` orders.
  final bool allowPendingCancellation;

  /// Enables optional generic B2B invoice capture fields (`MST`, legal name, address).
  final bool enableB2bInvoiceCapture;
}

/// Typed payment failure descriptor.
///
@immutable
class PaymentFailure extends Equatable {
  /// Creates a [PaymentFailure].
  const PaymentFailure({
    required this.code,
    required this.message,
  });

  /// Machine-readable error code.
  final String code;

  /// Safe user-facing or diagnostic message.
  final String message;

  @override
  List<Object?> get props => [code, message];
}
