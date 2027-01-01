import 'dart:convert';
import 'dart:typed_data';

import 'package:material_ui/material_ui.dart';

import '../../../../components.dart';
import '../../../../core.dart';
import '../../domain/entities/payment_entities.dart';

/// Displays an order confirmation receipt with localized UTF-8 plain-text export
/// (`receipt-<orderNumber>.txt`) via [MediaExportService].
///
class OrderReceiptView extends StatelessWidget {
  /// Creates an [OrderReceiptView].
  const OrderReceiptView({
    required this.order,
    this.exportService = const DefaultMediaExportService(),
    this.onOpenRefundPolicy,
    super.key,
  });

  /// Authoritative payment order record.
  final PaymentOrder order;

  /// Export service used to save/share `receipt-<orderNumber>.txt`.
  final MediaExportService exportService;

  /// Optional callback navigating to Refund/Complaint Policy on read-only states.
  final VoidCallback? onOpenRefundPolicy;

  /// Builds the localized UTF-8 receipt plain text.
  String buildReceiptText() {
    final buffer = StringBuffer()
      ..writeln('Order #${order.orderNumber}')
      ..writeln('Order ID: ${order.orderId}')
      ..writeln('Status: ${order.status.name}')
      ..writeln('Created (UTC): ${order.createdAtUtc.toIso8601String()}')
      ..writeln('Package: ${order.packageTitle}')
      ..writeln('Payment Method: ${order.providerId}')
      ..writeln(
        'Subtotal: ${order.quote.subtotal.toDecimalString()} ${order.quote.subtotal.currencyCode}',
      )
      ..writeln(
        'VAT/Tax: ${order.quote.taxAmount.toDecimalString()} ${order.quote.taxAmount.currencyCode}',
      )
      ..writeln(
        'Fees: ${order.quote.feeAmount.toDecimalString()} ${order.quote.feeAmount.currencyCode}',
      )
      ..writeln(
        'Total: ${order.quote.totalPayable.toDecimalString()} ${order.quote.totalPayable.currencyCode}',
      )
      ..writeln(
        'Reference: ${order.gatewayTransactionId ?? order.paymentMemo}',
      );
    return buffer.toString();
  }

  @override
  Widget build(BuildContext context) {
    final isReadOnlyDispute =
        order.status == PaymentOrderStatus.refunded ||
        order.status == PaymentOrderStatus.disputed;
    return PlatformCard(
      child: Column(
        crossAxisAlignment: CrossAxisAlignment.stretch,
        mainAxisSize: MainAxisSize.min,
        children: [
          Text(
            'Receipt #${order.orderNumber}',
            style: Theme.of(context).textTheme.titleLarge,
          ),
          const SizedBox(height: 8),
          Text('Status: ${order.status.name}'),
          Text(
            'Total: ${order.quote.totalPayable.toDecimalString()} ${order.quote.totalPayable.currencyCode}',
          ),
          Text('Method: ${order.providerId}'),
          if (isReadOnlyDispute && onOpenRefundPolicy != null) ...[
            const SizedBox(height: 12),
            PlatformButton(
              label: 'View Refund & Complaint Policy',
              variant: PlatformButtonVariant.text,
              onPressed: onOpenRefundPolicy,
            ),
          ],
          const SizedBox(height: 16),
          PlatformButton(
            label: 'Export Receipt',
            icon: Icons.download_outlined,
            onPressed: () async {
              final text = buildReceiptText();
              await exportService.save(
                MediaPayload(
                  bytes: Uint8List.fromList(utf8.encode(text)),
                  fileName: 'receipt-${order.orderNumber}.txt',
                  mimeType: 'text/plain; charset=utf-8',
                  textContent: text,
                  canCopy: true,
                ),
              );
            },
          ),
        ],
      ),
    );
  }
}
