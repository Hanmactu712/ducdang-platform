import 'package:material_ui/material_ui.dart';

import '../../../../components.dart';

import '../../domain/entities/auth_entities.dart';
import '../widgets/mfa_factor_picker.dart';

/// Turnkey 2FA challenge view supporting factor picking (`>1` factors), TOTP,
/// SMS OTP, and lost-device support guidance.
///
class MfaChallengeView extends StatefulWidget {
  /// Creates an [MfaChallengeView].
  const MfaChallengeView({
    required this.enrolledFactors,
    required this.onVerifyCode,
    this.onStartSmsChallenge,
    this.supportResetUrl,
    this.errorMessage,
    super.key,
  });

  /// Enrolled factors available for this sign-in challenge.
  final List<MfaFactorInfo> enrolledFactors;

  /// Callback submitting `(factorUid, code)`.
  final Future<void> Function(String factorUid, String code) onVerifyCode;

  /// Optional callback triggering an SMS OTP for SMS factors.
  final Future<void> Function(String factorUid)? onStartSmsChallenge;

  /// Optional support URL shown for lost-device recovery.
  final Uri? supportResetUrl;

  /// Optional localized error message (e.g. invalid OTP or CSP-blocked SMS).
  final String? errorMessage;

  @override
  State<MfaChallengeView> createState() => _MfaChallengeViewState();
}

class _MfaChallengeViewState extends State<MfaChallengeView> {
  final TextEditingController _code = TextEditingController();
  late String _selectedUid;

  @override
  void initState() {
    super.initState();
    _selectedUid = widget.enrolledFactors.isNotEmpty
        ? widget.enrolledFactors.first.uid
        : '';
  }

  @override
  void dispose() {
    _code.dispose();
    super.dispose();
  }

  @override
  Widget build(BuildContext context) {
    final selected = widget.enrolledFactors
        .where((f) => f.uid == _selectedUid)
        .firstOrNull;
    return Padding(
      padding: const EdgeInsets.all(24),
      child: Column(
        mainAxisSize: MainAxisSize.min,
        crossAxisAlignment: CrossAxisAlignment.stretch,
        children: [
          Text(
            'Two-factor verification',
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
          if (widget.enrolledFactors.length > 1) ...[
            MfaFactorPicker(
              factors: widget.enrolledFactors,
              selectedFactorUid: _selectedUid,
              onSelected: (f) => setState(() => _selectedUid = f.uid),
            ),
            const SizedBox(height: 12),
          ],
          if (selected?.factorType == MfaFactorType.sms &&
              widget.onStartSmsChallenge != null) ...[
            PlatformButton(
              label: 'Send SMS code',
              variant: PlatformButtonVariant.secondary,
              onPressed: () => widget.onStartSmsChallenge!(_selectedUid),
            ),
            const SizedBox(height: 12),
          ],
          PlatformTextField(
            label: '6-digit code',
            controller: _code,
            keyboardType: TextInputType.number,
          ),
          const SizedBox(height: 16),
          PlatformButton(
            label: 'Verify',
            expand: true,
            onPressed: () =>
                widget.onVerifyCode(_selectedUid, _code.text.trim()),
          ),
          if (widget.supportResetUrl != null) ...[
            const SizedBox(height: 12),
            Text(
              'Lost your authenticator? Contact support: ${widget.supportResetUrl}',
              style: Theme.of(context).textTheme.bodySmall,
              textAlign: TextAlign.center,
            ),
          ],
        ],
      ),
    );
  }
}
