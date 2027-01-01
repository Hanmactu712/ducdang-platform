import 'package:material_ui/material_ui.dart';

import '../../../../components.dart';

import '../../domain/entities/payment_entities.dart';
import '../widgets/direct_qr_payment_panel.dart';

/// Displays validated gateway payment instructions for either hosted top-level
/// redirect or direct VietQR/bank/crypto transfer.
///
class PaymentInstructionsView extends StatelessWidget {
  /// Creates a [PaymentInstructionsView].
  const PaymentInstructionsView({
    required this.instruction,
    required this.onCopyReference,
    this.onOpenHostedCheckout,
    this.onCancelOrder,
    super.key,
  });

  /// Validated payment instruction returned by a gateway adapter.
  final PaymentInstruction instruction;

  /// Callback copying reference/memo/account number.
  final Future<void> Function(String value) onCopyReference;

  /// Optional callback navigating top-level to [PaymentInstruction.checkoutUrl].
  final ValueChanged<Uri>? onOpenHostedCheckout;

  /// Optional cancellation action when `canCancel` is true.
  final VoidCallback? onCancelOrder;

  @override
  Widget build(BuildContext context) {
    final hostedUrl = instruction.checkoutUrl;
    return Column(
      crossAxisAlignment: CrossAxisAlignment.stretch,
      mainAxisSize: MainAxisSize.min,
      children: [
        if (instruction.kind == PaymentInstructionKind.hostedRedirect &&
            hostedUrl != null)
          PlatformCard(
            child: Column(
              crossAxisAlignment: CrossAxisAlignment.stretch,
              children: [
                Text(
                  'Complete payment securely',
                  style: Theme.of(context).textTheme.titleMedium,
                ),
                const SizedBox(height: 8),
                const Text(
                  'Continue in a new window on the verified payment provider page.',
                ),
                const SizedBox(height: 12),
                PlatformButton(
                  label: 'Proceed to payment',
                  expand: true,
                  onPressed: onOpenHostedCheckout == null
                      ? null
                      : () => onOpenHostedCheckout!(hostedUrl),
                ),
              ],
            ),
          )
        else
          DirectQrPaymentPanel(
            instruction: instruction,
            onCopyReference: onCopyReference,
          ),
        if (onCancelOrder != null) ...[
          const SizedBox(height: 8),
          PlatformButton(
            label: 'Cancel order',
            variant: PlatformButtonVariant.text,
            onPressed: onCancelOrder,
          ),
        ],
      ],
    );
  }
}
