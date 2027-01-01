import 'package:material_ui/material_ui.dart';

import '../../../../components.dart';

import '../../domain/entities/auth_entities.dart';

/// Turnkey TOTP authenticator enrollment view displaying QR setup, copyable
/// secret key, and 6-digit confirmation input.
///
class MfaEnrollmentView extends StatefulWidget {
  /// Creates an [MfaEnrollmentView].
  const MfaEnrollmentView({
    required this.setup,
    required this.onConfirmCode,
    required this.onCopySecret,
    this.errorMessage,
    super.key,
  });

  /// TOTP enrollment setup payload (`otpauth://` URI and base32 secret).
  final TotpEnrollmentSetup setup;

  /// Callback confirming enrollment with a 6-digit code.
  final Future<void> Function(String code) onConfirmCode;

  /// Screened clipboard copy callback for the base32 secret.
  final Future<void> Function(String secret) onCopySecret;

  /// Optional error banner message.
  final String? errorMessage;

  @override
  State<MfaEnrollmentView> createState() => _MfaEnrollmentViewState();
}

class _MfaEnrollmentViewState extends State<MfaEnrollmentView> {
  final TextEditingController _code = TextEditingController();

  @override
  void dispose() {
    _code.dispose();
    super.dispose();
  }

  @override
  Widget build(BuildContext context) {
    return Padding(
      padding: const EdgeInsets.all(24),
      child: Column(
        mainAxisSize: MainAxisSize.min,
        crossAxisAlignment: CrossAxisAlignment.stretch,
        children: [
          Text(
            'Set up authenticator app',
            style: Theme.of(context).textTheme.headlineSmall,
          ),
          const SizedBox(height: 16),
          if (widget.errorMessage != null) ...[
            PlatformBanner(
              message: widget.errorMessage!,
              tone: PlatformBannerTone.danger,
            ),
            const SizedBox(height: 12),
          ],
          Center(child: PlatformQrTile(data: widget.setup.otpAuthUri)),
          const SizedBox(height: 12),
          PlatformCopyableCodeRow(
            label: 'Manual setup key',
            value: widget.setup.secretKey,
            onCopy: widget.onCopySecret,
          ),
          const SizedBox(height: 12),
          PlatformTextField(
            label: '6-digit verification code',
            controller: _code,
            keyboardType: TextInputType.number,
          ),
          const SizedBox(height: 16),
          PlatformButton(
            label: 'Enable two-factor auth',
            expand: true,
            onPressed: () => widget.onConfirmCode(_code.text.trim()),
          ),
        ],
      ),
    );
  }
}
