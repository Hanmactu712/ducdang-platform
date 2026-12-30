import 'package:equatable/equatable.dart';
import '../../../../core.dart';

import '../../domain/entities/iap_entities.dart';
import '../../domain/entities/payment_entities.dart';

/// Immutable state emitted by [IapCubit].
///
class IapState extends Equatable {
  /// Creates an [IapState].
  const IapState({
    this.isAvailable = false,
    this.isLoading = false,
    this.products = const <IapStoreProduct>[],
    this.lastVerification,
    this.failure,
  });

  /// Whether store billing is supported on this platform.
  final bool isAvailable;

  /// Whether products or purchase verification are loading.
  final bool isLoading;

  /// Store-authoritative localized products.
  final List<IapStoreProduct> products;

  /// Most recent server-authoritative receipt verification result.
  final IapVerificationResult? lastVerification;

  /// Most recent failure, if any.
  final PaymentFailure? failure;

  @override
  List<Object?> get props => [
        isAvailable,
        isLoading,
        products,
        lastVerification,
        failure,
      ];
}

/// Cubit managing mobile IAP store loading, purchase/restore, interrupted resume
/// recovery, and server-authoritative receipt verification.
///
class IapCubit extends SafeCubit<IapState> {
  /// Creates an [IapCubit].
  IapCubit({
    required IapStoreAdapter storeAdapter,
    required IapReceiptVerificationPort verificationPort,
  })  : _storeAdapter = storeAdapter,
        _verificationPort = verificationPort,
        super(const IapState()) {
    trackSubscription(
      _storeAdapter.watchPurchaseUpdates().listen(_onPurchaseUpdate),
    );
  }

  final IapStoreAdapter _storeAdapter;
  final IapReceiptVerificationPort _verificationPort;

  /// Checks availability and loads store-authoritative localized product metadata.
  Future<void> loadProducts(Set<String> productIds) async {
    safeEmit(IapState(isLoading: true, products: state.products));
    final available = await _storeAdapter.isAvailable();
    if (!available) {
      safeEmit(const IapState());
      return;
    }
    final result = await _storeAdapter.loadProducts(productIds);
    result.when(
      ok: (products) => safeEmit(
        IapState(isAvailable: true, products: products),
      ),
      error: (failure) => safeEmit(
        IapState(isAvailable: true, failure: failure),
      ),
    );
  }

  /// Starts a native store purchase for [product].
  Future<void> buy(IapStoreProduct product) async {
    safeEmit(
      IapState(
        isAvailable: state.isAvailable,
        isLoading: true,
        products: state.products,
      ),
    );
    final result = await _storeAdapter.buyProduct(product);
    result.when(
      ok: (_) => safeEmit(
        IapState(isAvailable: state.isAvailable, products: state.products),
      ),
      error: (failure) => safeEmit(
        IapState(
          isAvailable: state.isAvailable,
          products: state.products,
          failure: failure,
        ),
      ),
    );
  }

  /// Restores prior purchases and subscriptions.
  Future<void> restorePurchases() async {
    safeEmit(
      IapState(
        isAvailable: state.isAvailable,
        isLoading: true,
        products: state.products,
      ),
    );
    final result = await _storeAdapter.restorePurchases();
    result.when(
      ok: (_) => safeEmit(
        IapState(isAvailable: state.isAvailable, products: state.products),
      ),
      error: (failure) => safeEmit(
        IapState(
          isAvailable: state.isAvailable,
          products: state.products,
          failure: failure,
        ),
      ),
    );
  }

  Future<void> _onPurchaseUpdate(IapPurchaseReceipt receipt) async {
    if (receipt.status == IapPurchaseState.canceled) {
      safeEmit(
        IapState(
          isAvailable: state.isAvailable,
          products: state.products,
          failure: const PaymentFailure(
            code: 'IAP_CANCELED',
            message: 'Purchase cancelled.',
          ),
        ),
      );
      return;
    }
    if (receipt.status == IapPurchaseState.error) {
      safeEmit(
        IapState(
          isAvailable: state.isAvailable,
          products: state.products,
          failure: const PaymentFailure(
            code: 'IAP_ERROR',
            message: 'Store purchase error.',
          ),
        ),
      );
      return;
    }
    if (receipt.status == IapPurchaseState.pending) {
      safeEmit(
        IapState(
          isAvailable: state.isAvailable,
          products: state.products,
          lastVerification: const IapVerificationResult(
            outcome: IapVerificationOutcome.pending,
          ),
        ),
      );
      return;
    }
    final verification = await _verificationPort.verifyReceipt(receipt);
    verification.when(
      ok: (result) => safeEmit(
        IapState(
          isAvailable: state.isAvailable,
          products: state.products,
          lastVerification: result,
        ),
      ),
      error: (failure) => safeEmit(
        IapState(
          isAvailable: state.isAvailable,
          products: state.products,
          failure: failure,
        ),
      ),
    );
  }
}
