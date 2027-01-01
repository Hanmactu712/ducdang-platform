import 'package:material_ui/material_ui.dart';

import '../../../../components.dart';
import '../../../../core.dart';
import '../../domain/entities/payment_entities.dart';
import '../cubits/checkout_cubit.dart';
import 'order_receipt_view.dart';
import 'order_review_step_view.dart';
import 'payment_instructions_view.dart';

/// Multi-step MoIT-compliant checkout flow view rendering review/edit,
/// gateway instructions, or confirmation receipt based on [CheckoutState].
///
class CheckoutFlowView extends StatelessWidget {
  /// Creates a [CheckoutFlowView].
  const CheckoutFlowView({
    required this.state,
    required this.onTermsChanged,
    required this.onSubmit,
    required this.onCopyReference,
    this.onB2bInvoiceChanged,
    this.enableB2bInvoice = false,
    this.onOpenHostedCheckout,
    this.onEditOrder,
    this.onOpenRefundPolicy,
    this.exportService = const DefaultMediaExportService(),
    super.key,
  });

  /// Active checkout state snapshot.
  final CheckoutState state;

  /// Consent checkbox callback.
  final ValueChanged<bool> onTermsChanged;

  /// Submit order callback.
  final VoidCallback onSubmit;

  /// Copy reference callback for direct-QR instructions.
  final Future<void> Function(String value) onCopyReference;

  /// Optional B2B invoice update callback.
  final ValueChanged<B2bInvoiceInfo?>? onB2bInvoiceChanged;

  /// Whether optional B2B invoice capture fields are enabled.
  final bool enableB2bInvoice;

  /// Optional top-level hosted checkout launch callback.
  final ValueChanged<Uri>? onOpenHostedCheckout;

  /// Optional callback returning to item selection/edit.
  final VoidCallback? onEditOrder;

  /// Optional refund policy navigation callback.
  final VoidCallback? onOpenRefundPolicy;

  /// Receipt export service.
  final MediaExportService exportService;

  @override
  Widget build(BuildContext context) {
    final order = state.order;
    final instruction = state.instruction;
    if (order != null && order.status == PaymentOrderStatus.fulfilled) {
      return OrderReceiptView(
        order: order,
        exportService: exportService,
        onOpenRefundPolicy: onOpenRefundPolicy,
      );
    }
    if (order != null && instruction != null) {
      return PaymentInstructionsView(
        instruction: instruction,
        onCopyReference: onCopyReference,
        onOpenHostedCheckout: onOpenHostedCheckout,
      );
    }
    final quote = state.quote;
    if (quote == null) {
      return const PlatformEmptyState(
        title: 'No item selected',
        subtitle: 'Choose a package or plan to review your order.',
        icon: Icons.shopping_cart_outlined,
      );
    }
    return OrderReviewStepView(
      quote: quote,
      termsAccepted: state.termsAccepted,
      onTermsChanged: onTermsChanged,
      onSubmit: onSubmit,
      onEditOrder: onEditOrder,
      enableB2bInvoice: enableB2bInvoice,
      b2bInvoice: state.b2bInvoice,
      onB2bInvoiceChanged: onB2bInvoiceChanged,
      isSubmitting: state.isSubmitting,
      errorMessage: state.failure?.message,
    );
  }
}
