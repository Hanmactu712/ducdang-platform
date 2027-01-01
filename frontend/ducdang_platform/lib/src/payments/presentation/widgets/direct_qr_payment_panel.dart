import 'package:material_ui/material_ui.dart';

import '../../../../components.dart';

import '../../domain/entities/payment_entities.dart';

/// Renders direct VietQR / bank-transfer or crypto QR payment instructions
/// with copyable reference memo and account metadata.
///
class DirectQrPaymentPanel extends StatelessWidget {
  /// Creates a [DirectQrPaymentPanel].
  const DirectQrPaymentPanel({
    required this.instruction,
    required this.onCopyReference,
    super.key,
  });

  /// Validated direct-QR payment instruction.
  final PaymentInstruction instruction;

  /// Callback copying payment reference/memo or wallet address.
  final Future<void> Function(String value) onCopyReference;

  @override
  Widget build(BuildContext context) {
    final qr = instruction.qrPayload ?? '';
    return PlatformCard(
      child: Column(
        crossAxisAlignment: CrossAxisAlignment.stretch,
        mainAxisSize: MainAxisSize.min,
        children: [
          if (qr.isNotEmpty) Center(child: PlatformQrTile(data: qr)),
          if (instruction.bankName != null) ...[
            const SizedBox(height: 12),
            Text('Bank: ${instruction.bankName}'),
          ],
          if (instruction.accountHolder != null)
            Text('Account holder: ${instruction.accountHolder}'),
          if (instruction.accountNumber != null) ...[
            const SizedBox(height: 8),
            PlatformCopyableCodeRow(
              label: 'Account number',
              value: instruction.accountNumber!,
              onCopy: onCopyReference,
            ),
          ],
          if (instruction.transferMemo != null) ...[
            const SizedBox(height: 8),
            PlatformCopyableCodeRow(
              label: 'Transfer memo',
              value: instruction.transferMemo!,
              onCopy: onCopyReference,
            ),
          ],
        ],
      ),
    );
  }
}
