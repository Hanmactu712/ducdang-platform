import 'package:material_ui/material_ui.dart';

import '../../../../components.dart';

import '../../domain/entities/payment_entities.dart';
import '../widgets/money_text.dart';
import '../widgets/order_status_badge.dart';

/// Displays paginated payment order history with semantic status badges and
/// exact [MoneyText] totals.
///
class OrderHistoryView extends StatelessWidget {
  /// Creates an [OrderHistoryView].
  const OrderHistoryView({
    required this.orders,
    required this.onSelectOrder,
    super.key,
  });

  /// Authoritative payment orders.
  final List<PaymentOrder> orders;

  /// Callback opening a selected order detail/receipt view.
  final ValueChanged<PaymentOrder> onSelectOrder;

  @override
  Widget build(BuildContext context) {
    if (orders.isEmpty) {
      return const PlatformEmptyState(
        title: 'No orders yet',
        subtitle: 'Completed and pending orders will appear here.',
        icon: Icons.receipt_long_outlined,
      );
    }
    return ListView.separated(
      padding: const EdgeInsets.all(16),
      itemCount: orders.length,
      separatorBuilder: (_, _) => const SizedBox(height: 8),
      itemBuilder: (context, index) {
        final order = orders[index];
        return PlatformCard(
          onTap: () => onSelectOrder(order),
          child: Row(
            children: [
              Expanded(
                child: Column(
                  crossAxisAlignment: CrossAxisAlignment.start,
                  children: [
                    Text(
                      'Order #${order.orderNumber}',
                      style: Theme.of(context).textTheme.titleSmall,
                    ),
                    const SizedBox(height: 4),
                    Text(order.packageTitle),
                    const SizedBox(height: 6),
                    OrderStatusBadge(status: order.status),
                  ],
                ),
              ),
              MoneyText(money: order.quote.totalPayable),
            ],
          ),
        );
      },
    );
  }
}
