import 'package:equatable/equatable.dart';
import '../../../../core.dart';

import '../../domain/entities/payment_entities.dart';
import '../../domain/services/gateway_and_repository.dart';

/// Immutable state emitted by [OrderTrackingCubit].
///
class OrderTrackingState extends Equatable {
  /// Creates an [OrderTrackingState].
  const OrderTrackingState({
    this.isLoading = false,
    this.order,
    this.failure,
  });

  /// Whether an authoritative status check is running.
  final bool isLoading;

  /// Latest authoritative order snapshot.
  final PaymentOrder? order;

  /// Most recent tracking failure, if any.
  final PaymentFailure? failure;

  /// Whether the active order should display read-only refund/dispute UI.
  bool get isReadOnlyPostPayment =>
      order?.status == PaymentOrderStatus.refunded ||
      order?.status == PaymentOrderStatus.disputed;

  /// Whether user-initiated cancellation is permitted on the active order.
  bool get canCancelPending =>
      order?.status == PaymentOrderStatus.pendingPayment &&
      (order?.canCancel ?? false);

  @override
  List<Object?> get props => [isLoading, order, failure];
}

/// Cubit tracking authoritative order status, handling gateway return URIs
/// (ignoring tampered client query status flags), and pending cancellation.
///
class OrderTrackingCubit extends SafeCubit<OrderTrackingState> {
  /// Creates an [OrderTrackingCubit].
  OrderTrackingCubit({required PaymentRepository repository})
      : _repository = repository,
        super(const OrderTrackingState());

  final PaymentRepository _repository;

  /// Ignores tampered query status flags (e.g. `?status=success`, `?vnp_ResponseCode=00`)
  /// and always re-queries authoritative server status before watching live updates.
  Future<void> recoverFromReturnUri(Uri returnUri) async {
    final rawOrderId = returnUri.queryParameters['orderId'];
    final orderId = RouteParamValidator.validateSafeId(rawOrderId);
    if (orderId == null) {
      safeEmit(
        const OrderTrackingState(
          failure: PaymentFailure(
            code: 'INVALID_ORDER_ID',
            message: 'Missing or invalid orderId in return URL.',
          ),
        ),
      );
      return;
    }
    await loadAndWatch(orderId);
  }

  /// Queries authoritative order status and subscribes to live status updates.
  Future<void> loadAndWatch(String orderId) async {
    safeEmit(const OrderTrackingState(isLoading: true));
    final result = await _repository.getOrderStatus(orderId);
    result.when(
      ok: (order) {
        safeEmit(OrderTrackingState(order: order));
        trackSubscription(
          _repository.watchOrderStatus(orderId).listen((updated) {
            safeEmit(OrderTrackingState(order: updated));
          }),
        );
      },
      error: (failure) => safeEmit(OrderTrackingState(failure: failure)),
    );
  }

  /// Cancels the active order when it is `pendingPayment` and host-enabled.
  Future<void> cancelPending() async {
    final current = state.order;
    if (current == null || !state.canCancelPending) return;
    safeEmit(OrderTrackingState(isLoading: true, order: current));
    final result = await _repository.cancelPendingOrder(current.orderId);
    result.when(
      ok: (updated) => safeEmit(OrderTrackingState(order: updated)),
      error: (failure) =>
          safeEmit(OrderTrackingState(order: current, failure: failure)),
    );
  }
}
