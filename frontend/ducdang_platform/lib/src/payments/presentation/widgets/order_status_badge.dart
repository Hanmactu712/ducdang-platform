import 'package:material_ui/material_ui.dart';

import '../../../../components.dart';

import '../../domain/entities/payment_entities.dart';

/// Semantic status badge for all authoritative [PaymentOrderStatus] values.
///
class OrderStatusBadge extends StatelessWidget {
  /// Creates an [OrderStatusBadge].
  const OrderStatusBadge({
    required this.status,
    super.key,
  });

  /// Authoritative payment order lifecycle status.
  final PaymentOrderStatus status;

  @override
  Widget build(BuildContext context) {
    final scheme = Theme.of(context).colorScheme;
    final (label, color) = switch (status) {
      PaymentOrderStatus.pendingReview => ('Pending review', scheme.secondary),
      PaymentOrderStatus.pendingPayment => ('Pending payment', Colors.orange),
      PaymentOrderStatus.processing => ('Processing', scheme.primary),
      PaymentOrderStatus.fulfilled => ('Fulfilled', Colors.green),
      PaymentOrderStatus.underpaidRequiresReview => (
        'Underpaid review',
        Colors.deepOrange,
      ),
      PaymentOrderStatus.expired => ('Expired', scheme.outline),
      PaymentOrderStatus.cancelled => ('Cancelled', scheme.outline),
      PaymentOrderStatus.refunded => ('Refunded', Colors.blueGrey),
      PaymentOrderStatus.disputed => ('Disputed', scheme.error),
      PaymentOrderStatus.failed => ('Failed', scheme.error),
    };
    return PlatformStatusBadge(label: label, color: color);
  }
}
