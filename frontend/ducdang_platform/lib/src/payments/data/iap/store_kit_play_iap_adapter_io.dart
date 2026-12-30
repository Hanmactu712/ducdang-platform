import 'dart:async';
import 'dart:io' show Platform;

import 'package:in_app_purchase/in_app_purchase.dart';
import '../../../../core.dart';

import '../../domain/entities/iap_entities.dart';
import '../../domain/entities/payment_entities.dart';

/// Mobile StoreKit / Google Play [IapStoreAdapter] isolated under `!kIsWeb`.
///
class StoreKitPlayIapAdapter implements IapStoreAdapter {
  /// Creates a [StoreKitPlayIapAdapter].
  StoreKitPlayIapAdapter({InAppPurchase? plugin}) : _plugin = plugin;

  InAppPurchase? _plugin;
  final Map<String, ProductDetails> _productCache = <String, ProductDetails>{};

  InAppPurchase get _iap => _plugin ??= InAppPurchase.instance;

  @override
  Future<bool> isAvailable() => _iap.isAvailable();

  @override
  Future<Result<List<IapStoreProduct>, PaymentFailure>> loadProducts(
    Set<String> productIds,
  ) async {
    final response = await _iap.queryProductDetails(productIds);
    if (response.error != null) {
      return Result.error(
        PaymentFailure(
          code: response.error!.code,
          message: response.error!.message,
        ),
      );
    }
    final isIos = Platform.isIOS;
    final managementUri = Uri.parse(
      isIos
          ? 'https://apps.apple.com/account/subscriptions'
          : 'https://play.google.com/store/account/subscriptions',
    );
    final products = <IapStoreProduct>[];
    for (final details in response.productDetails) {
      _productCache[details.id] = details;
      products.add(
        IapStoreProduct(
          productId: details.id,
          title: details.title,
          description: details.description,
          productType: IapProductType.consumable,
          localizedPriceDisplay: details.price,
          currencyCode: details.currencyCode,
          managementUrl: managementUri,
        ),
      );
    }
    return Result.ok(products);
  }

  @override
  Future<Result<void, PaymentFailure>> buyProduct(
    IapStoreProduct product,
  ) async {
    final details = _productCache[product.productId];
    if (details == null) {
      return const Result.error(
        PaymentFailure(
          code: 'PRODUCT_NOT_LOADED',
          message: 'Load store products before initiating purchase.',
        ),
      );
    }
    final param = PurchaseParam(productDetails: details);
    final ok = product.productType == IapProductType.consumable
        ? await _iap.buyConsumable(purchaseParam: param)
        : await _iap.buyNonConsumable(purchaseParam: param);
    return ok
        ? const Result.ok(null)
        : const Result.error(
            PaymentFailure(
              code: 'IAP_START_FAILED',
              message: 'Unable to start store purchase flow.',
            ),
          );
  }

  @override
  Future<Result<void, PaymentFailure>> restorePurchases() async {
    await _iap.restorePurchases();
    return const Result.ok(null);
  }

  @override
  Stream<IapPurchaseReceipt> watchPurchaseUpdates() {
    final platform = Platform.isIOS
        ? IapStorePlatform.appStore
        : IapStorePlatform.googlePlay;
    return _iap.purchaseStream.expand((list) => list).map(
          (p) => IapPurchaseReceipt(
            platform: platform,
            productId: p.productID,
            transactionId: p.purchaseID ?? '',
            verificationData: p.verificationData.serverVerificationData,
            status: switch (p.status) {
              PurchaseStatus.pending => IapPurchaseState.pending,
              PurchaseStatus.purchased => IapPurchaseState.purchased,
              PurchaseStatus.restored => IapPurchaseState.restored,
              PurchaseStatus.error => IapPurchaseState.error,
              PurchaseStatus.canceled => IapPurchaseState.canceled,
            },
          ),
        );
  }
}
