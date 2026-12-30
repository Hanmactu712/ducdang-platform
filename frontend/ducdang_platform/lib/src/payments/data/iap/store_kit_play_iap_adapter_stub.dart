import '../../../../core.dart';

import '../../domain/entities/iap_entities.dart';
import '../../domain/entities/payment_entities.dart';

/// Web/unsupported stub implementation of [IapStoreAdapter].
class StoreKitPlayIapAdapter implements IapStoreAdapter {
  /// Creates a stub [StoreKitPlayIapAdapter] returning unavailable on Web.
  const StoreKitPlayIapAdapter();

  @override
  Future<bool> isAvailable() async => false;

  @override
  Future<Result<List<IapStoreProduct>, PaymentFailure>> loadProducts(
    Set<String> productIds,
  ) async =>
      const Result.error(
        PaymentFailure(
          code: 'IAP_UNSUPPORTED_PLATFORM',
          message: 'In-app purchases are not available on this platform.',
        ),
      );

  @override
  Future<Result<void, PaymentFailure>> buyProduct(
    IapStoreProduct product,
  ) async =>
      const Result.error(
        PaymentFailure(
          code: 'IAP_UNSUPPORTED_PLATFORM',
          message: 'In-app purchases are not available on this platform.',
        ),
      );

  @override
  Future<Result<void, PaymentFailure>> restorePurchases() async =>
      const Result.error(
        PaymentFailure(
          code: 'IAP_UNSUPPORTED_PLATFORM',
          message: 'In-app purchases are not available on this platform.',
        ),
      );

  @override
  Stream<IapPurchaseReceipt> watchPurchaseUpdates() =>
      const Stream<IapPurchaseReceipt>.empty();
}
