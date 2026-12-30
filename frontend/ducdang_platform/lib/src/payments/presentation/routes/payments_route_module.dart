import 'package:flutter/widgets.dart';
import '../../../../core.dart';

/// Route module registering `/payments/return` and `/payments/orders/:orderId`.
///
class PaymentsRouteModule implements PlatformRouteModule {
  /// Creates a [PaymentsRouteModule].
  const PaymentsRouteModule({
    required this.returnBuilder,
    required this.orderDetailBuilder,
  });

  /// Builds `/payments/return` recovery view.
  final Widget Function(BuildContext context, Uri returnUri) returnBuilder;

  /// Builds `/payments/orders/:orderId` tracking view.
  final Widget Function(BuildContext context, String orderId)
      orderDetailBuilder;

  @override
  List<PlatformRouteDefinition> get routes => [
        PlatformRouteDefinition(
          path: '/payments/return',
          name: 'payments_return',
          pageBuilder: (context, data) =>
              returnBuilder(context, data.state.uri),
        ),
        PlatformRouteDefinition(
          path: '/payments/orders/:orderId',
          name: 'payments_order_detail',
          pathParams: const [
            PlatformRouteParamRule<String>(
              name: 'orderId',
              parse: RouteParamValidator.validateSafeId,
            ),
          ],
          pageBuilder: (context, data) =>
              orderDetailBuilder(context, data.param<String>('orderId')),
        ),
      ];
}
