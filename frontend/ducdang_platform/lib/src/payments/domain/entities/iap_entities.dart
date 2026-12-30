import 'package:equatable/equatable.dart';
import 'package:meta/meta.dart';
import '../../../../core.dart';

import 'payment_entities.dart';

/// Supported mobile in-app purchase product categories.
enum IapProductType {
  /// One-time consumable item.
  consumable,

  /// Permanent non-consumable entitlement.
  nonConsumable,

  /// Auto-renewing subscription.
  subscription,
}

/// Mobile store platform.
enum IapStorePlatform {
  /// Apple App Store (`StoreKit`).
  appStore,

  /// Google Play Billing.
  googlePlay,
}

/// Client purchase update state.
enum IapPurchaseState {
  /// Pending store action / approval.
  pending,

  /// Purchase completed on device; awaiting server verification.
  purchased,

  /// Restored prior purchase.
  restored,

  /// Store error.
  error,

  /// Cancelled by user.
  canceled,
}

/// Server-authoritative receipt verification outcome.
enum IapVerificationOutcome {
  /// Verified and entitlement granted.
  verified,

  /// Verification still pending.
  pending,

  /// Purchase already owned on current account.
  alreadyOwned,

  /// Purchase bound to a different account (do not grant entitlement).
  accountConflict,

  /// Receipt invalid or rejected.
  rejected,
}

/// Store-authoritative mobile IAP product metadata.
///
@immutable
class IapStoreProduct extends Equatable {
  /// Creates an [IapStoreProduct].
  const IapStoreProduct({
    required this.productId,
    required this.title,
    required this.description,
    required this.productType,
    required this.localizedPriceDisplay,
    required this.currencyCode,
    this.billingPeriod,
    this.autoRenewalDisclosure,
    this.managementUrl,
  });

  /// Store product identifier.
  final String productId;

  /// Localized product title from store SDK.
  final String title;

  /// Localized product description from store SDK.
  final String description;

  /// Product category.
  final IapProductType productType;

  /// Store-authoritative localized display price (never computed via `double`).
  final String localizedPriceDisplay;

  /// Store currency code.
  final String currencyCode;

  /// Optional billing period label for subscriptions (e.g. `'month'`).
  final String? billingPeriod;

  /// Required pre-purchase auto-renewal disclosure for subscriptions.
  final String? autoRenewalDisclosure;

  /// OS subscription management deep link (`apps.apple.com` / `play.google.com`).
  final Uri? managementUrl;

  @override
  List<Object?> get props => [
        productId,
        title,
        description,
        productType,
        localizedPriceDisplay,
        currencyCode,
        billingPeriod,
        autoRenewalDisclosure,
        managementUrl,
      ];
}

/// Purchase receipt submitted to [IapReceiptVerificationPort].
///
@immutable
class IapPurchaseReceipt extends Equatable {
  /// Creates an [IapPurchaseReceipt].
  const IapPurchaseReceipt({
    required this.platform,
    required this.productId,
    required this.transactionId,
    required this.verificationData,
    required this.status,
    this.originalTransactionId,
  });

  /// Source store platform.
  final IapStorePlatform platform;

  /// Purchased product identifier.
  final String productId;

  /// Transaction identifier.
  final String transactionId;

  /// Optional original transaction identifier for renewals/restores.
  final String? originalTransactionId;

  /// Signed receipt / purchase token payload.
  final String verificationData;

  /// Store purchase status.
  final IapPurchaseState status;

  @override
  List<Object?> get props => [
        platform,
        productId,
        transactionId,
        originalTransactionId,
        verificationData,
        status,
      ];
}

/// Server verification result returned by [IapReceiptVerificationPort].
///
@immutable
class IapVerificationResult extends Equatable {
  /// Creates an [IapVerificationResult].
  const IapVerificationResult({
    required this.outcome,
    this.orderId,
    this.errorCode,
  });

  /// Verification outcome.
  final IapVerificationOutcome outcome;

  /// Optional backend order identifier.
  final String? orderId;

  /// Optional error code.
  final String? errorCode;

  @override
  List<Object?> get props => [outcome, orderId, errorCode];
}

/// StoreKit / Google Play billing adapter port (isolated under `!kIsWeb`).
///
abstract interface class IapStoreAdapter {
  /// Whether native store billing is available on this device/platform.
  Future<bool> isAvailable();

  /// Loads localized store product metadata.
  Future<Result<List<IapStoreProduct>, PaymentFailure>> loadProducts(
    Set<String> productIds,
  );

  /// Initiates a purchase flow for [product].
  Future<Result<void, PaymentFailure>> buyProduct(IapStoreProduct product);

  /// Restores prior purchases / subscriptions.
  Future<Result<void, PaymentFailure>> restorePurchases();

  /// Emits purchase updates including interrupted/resumed transactions.
  Stream<IapPurchaseReceipt> watchPurchaseUpdates();
}

/// Backend receipt verification port strictly authoritative for entitlements.
///
abstract interface class IapReceiptVerificationPort {
  /// Verifies [receipt] server-side before unlocking any entitlement.
  Future<Result<IapVerificationResult, PaymentFailure>> verifyReceipt(
    IapPurchaseReceipt receipt,
  );
}
