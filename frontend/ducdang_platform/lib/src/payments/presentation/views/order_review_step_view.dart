import 'package:material_ui/material_ui.dart';

import '../../../../components.dart';

import '../../domain/entities/payment_entities.dart';
import '../widgets/b2b_invoice_fields.dart';
import '../widgets/money_text.dart';
import '../widgets/terms_consent_checkbox.dart';

/// MoIT-compliant order review step showing itemized totals, optional B2B
/// invoice capture, un-prechecked terms consent, and edit/submit actions.
///
class OrderReviewStepView extends StatelessWidget {
  /// Creates an [OrderReviewStepView].
  const OrderReviewStepView({
    required this.quote,
    required this.termsAccepted,
    required this.onTermsChanged,
    required this.onSubmit,
    this.onEditOrder,
    this.enableB2bInvoice = false,
    this.b2bInvoice,
    this.onB2bInvoiceChanged,
    this.isSubmitting = false,
    this.errorMessage,
    super.key,
  });

  /// Server-authoritative quote snapshot.
  final OrderQuote quote;

  /// Explicit un-prechecked consent flag.
  final bool termsAccepted;

  /// Consent toggle callback.
  final ValueChanged<bool> onTermsChanged;

  /// Order submission callback.
  final VoidCallback onSubmit;

  /// Optional callback allowing the buyer to edit item/quantity before paying.
  final VoidCallback? onEditOrder;

  /// Enables generic B2B invoice inputs (`MST`, company name, address).
  final bool enableB2bInvoice;

  /// Current B2B invoice draft, if any.
  final B2bInvoiceInfo? b2bInvoice;

  /// Callback updating the B2B invoice draft.
  final ValueChanged<B2bInvoiceInfo?>? onB2bInvoiceChanged;

  /// Disables submit button while request is in flight.
  final bool isSubmitting;

  /// Optional inline validation or server failure message.
  final String? errorMessage;

  @override
  Widget build(BuildContext context) {
    return PlatformCard(
      child: Column(
        crossAxisAlignment: CrossAxisAlignment.stretch,
        mainAxisSize: MainAxisSize.min,
        children: [
          Text(
            'Review your order',
            style: Theme.of(context).textTheme.titleLarge,
          ),
          const SizedBox(height: 12),
          if (errorMessage != null) ...[
            PlatformBanner(
              message: errorMessage!,
              tone: PlatformBannerTone.danger,
            ),
            const SizedBox(height: 12),
          ],
          _SummaryRow(
            label: 'Subtotal',
            child: MoneyText(money: quote.subtotal),
          ),
          _SummaryRow(
            label: 'Tax / VAT',
            child: MoneyText(money: quote.taxAmount),
          ),
          _SummaryRow(
            label: 'Fees',
            child: MoneyText(money: quote.feeAmount),
          ),
          const Divider(height: 24),
          _SummaryRow(
            label: 'Total payable',
            child: MoneyText(
              money: quote.totalPayable,
              style: Theme.of(context).textTheme.titleMedium,
            ),
          ),
          if (enableB2bInvoice && onB2bInvoiceChanged != null) ...[
            const SizedBox(height: 16),
            B2bInvoiceFields(
              initialValue: b2bInvoice,
              onChanged: onB2bInvoiceChanged!,
            ),
          ],
          const SizedBox(height: 12),
          TermsConsentCheckbox(
            value: termsAccepted,
            onChanged: onTermsChanged,
          ),
          const SizedBox(height: 12),
          PlatformButton(
            label: 'Place order',
            expand: true,
            isLoading: isSubmitting,
            onPressed: isSubmitting ? null : onSubmit,
          ),
          if (onEditOrder != null)
            PlatformButton(
              label: 'Edit order',
              variant: PlatformButtonVariant.text,
              onPressed: isSubmitting ? null : onEditOrder,
            ),
        ],
      ),
    );
  }
}

class _SummaryRow extends StatelessWidget {
  const _SummaryRow({required this.label, required this.child});

  final String label;
  final Widget child;

  @override
  Widget build(BuildContext context) {
    return Padding(
      padding: const EdgeInsets.symmetric(vertical: 4),
      child: Row(
        mainAxisAlignment: MainAxisAlignment.spaceBetween,
        children: [
          Text(label),
          child,
        ],
      ),
    );
  }
}
