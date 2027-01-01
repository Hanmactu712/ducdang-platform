import 'package:ducdang_platform/ducdang_platform.dart';
import 'package:material_ui/material_ui.dart';

import '../showcase_services.dart';
import '../widgets/showcase_section.dart';

/// Showcases `security.dart`: gates, URL validation, and input validators.
class SecurityPage extends StatefulWidget {
  /// Creates a [SecurityPage].
  const new({required this.services, super.key});

  /// Shared sandbox services.
  final ShowcaseServices services;

  @override
  State<SecurityPage> createState() => _SecurityPageState();
}

class _SecurityPageState extends State<SecurityPage> {
  bool _screenProtected = true;
  bool _lockBypassed = false;
  bool _authSuccess = true;
  String _lastForceRelogin = 'Not triggered';

  final TextEditingController _urlController = TextEditingController(
    text: 'https://online.gov.vn/Home/WebDetails/123456',
  );
  final TextEditingController _emailController = TextEditingController(
    text: 'admin@example.com',
  );
  final TextEditingController _hotlineController = TextEditingController(
    text: '0901234567',
  );
  final TextEditingController _mstController = TextEditingController(
    text: '0123456789-001',
  );
  final TextEditingController _totpController = TextEditingController(
    text: '123456',
  );

  @override
  void dispose() {
    _urlController.dispose();
    _emailController.dispose();
    _hotlineController.dispose();
    _mstController.dispose();
    _totpController.dispose();
    super.dispose();
  }

  @override
  Widget build(BuildContext context) {
    final semantic =
        Theme.of(context).extension<PlatformSemanticColors>() ??
        PlatformSemanticColors.light;

    widget.services.localAuthAdapter.shouldSucceed = _authSuccess;
    final validatedUrl = widget.services.secureUrlHelper.validateExternalUrl(
      _urlController.text,
      allowedHosts: const <String>{'online.gov.vn', 'example.com'},
    );

    return CanonicalConstrainedFeed(
      maxWidth: 1080,
      children: [
        // 1. InactivityLockGate & ScreenProtectionGate
        ShowcaseSection(
          title: 'InactivityLockGate & ScreenProtectionGate',
          subtitle: 'Demonstrates idle timeout lock wrapper and screenshot/recording shield.',
          barrelTag: 'security.dart',
          child: Column(
            crossAxisAlignment: CrossAxisAlignment.start,
            children: [
              Wrap(
                spacing: PlatformSpacing.md,
                runSpacing: PlatformSpacing.sm,
                children: [
                  FilterChip(
                    label: Text(
                      'Screen Protection: ${_screenProtected ? "ON" : "OFF"}',
                    ),
                    selected: _screenProtected,
                    onSelected: (v) => setState(() => _screenProtected = v),
                  ),
                  FilterChip(
                    label: Text(
                      'Bypass Lock (Legal): ${_lockBypassed ? "ON" : "OFF"}',
                    ),
                    selected: _lockBypassed,
                    onSelected: (v) => setState(() => _lockBypassed = v),
                  ),
                  FilterChip(
                    label: Text(
                      'Biometric Passes: ${_authSuccess ? "YES" : "NO"}',
                    ),
                    selected: _authSuccess,
                    onSelected: (v) => setState(() => _authSuccess = v),
                  ),
                ],
              ),
              const SizedBox(height: PlatformSpacing.md),
              ScreenProtectionGate(
                service: widget.services.screenProtectionService,
                enabled: _screenProtected,
                child: InactivityLockGate(
                  isAuthenticated: true,
                  isWebOverride: false,
                  inactivityThreshold: const Duration(seconds: 30),
                  localAuth: widget.services.localAuthAdapter,
                  isBypassActive: () => _lockBypassed,
                  onForceRelogin: () {
                    setState(() {
                      _lastForceRelogin =
                          'Triggered at ${DateTime.now().toIso8601String()}';
                    });
                  },
                  child: Container(
                    width: double.infinity,
                    padding: const EdgeInsets.all(PlatformSpacing.lg),
                    decoration: BoxDecoration(
                      border: Border.all(
                        color: _screenProtected
                            ? semantic.success
                            : semantic.warning,
                        width: 2,
                      ),
                      borderRadius: BorderRadius.circular(PlatformRadii.md),
                    ),
                    child: Column(
                      crossAxisAlignment: CrossAxisAlignment.start,
                      children: [
                        Row(
                          children: [
                            Icon(
                              _screenProtected
                                  ? Icons.security
                                  : Icons.shield_outlined,
                              color: _screenProtected
                                  ? semantic.success
                                  : semantic.warning,
                            ),
                            const SizedBox(width: PlatformSpacing.sm),
                            Text(
                              _screenProtected
                                  ? 'Protected Content (FLAG_SECURE requested)'
                                  : 'Unprotected Content',
                              style: Theme.of(context).textTheme.titleSmall,
                            ),
                          ],
                        ),
                        const SizedBox(height: PlatformSpacing.xs),
                        Text(
                          'Wrapped in InactivityLockGate (30s demo threshold, '
                          'Web override=false). Force re-login: $_lastForceRelogin',
                          style: Theme.of(context).textTheme.bodySmall,
                        ),
                      ],
                    ),
                  ),
                ),
              ),
            ],
          ),
        ),
        const SizedBox(height: PlatformSpacing.lg),

        // 2. SecureUrlHelper
        ShowcaseSection(
          title: 'SecureUrlHelper',
          subtitle: 'Validates external URLs against scheme, userinfo, and host allow-lists.',
          barrelTag: 'security.dart',
          child: Column(
            crossAxisAlignment: CrossAxisAlignment.start,
            children: [
              PlatformTextField(
                label: 'External URL (allowed: online.gov.vn, example.com)',
                controller: _urlController,
                onChanged: (_) => setState(() {}),
              ),
              const SizedBox(height: PlatformSpacing.sm),
              PlatformBanner(
                tone: validatedUrl != null
                    ? PlatformBannerTone.success
                    : PlatformBannerTone.danger,
                message: validatedUrl != null
                    ? 'ALLOWED: $validatedUrl'
                    : 'BLOCKED: Failed scheme, userinfo, or allow-list check.',
              ),
            ],
          ),
        ),
        const SizedBox(height: PlatformSpacing.lg),

        // 3. PlatformInputValidators
        ShowcaseSection(
          title: 'PlatformInputValidators',
          subtitle: 'Live checks for email, VN hotline, MST tax code, and 6-digit TOTP.',
          barrelTag: 'security.dart',
          child: Column(
            children: [
              _ValidatorRow(
                label: 'Email',
                controller: _emailController,
                isValid: PlatformInputValidators.isValidEmail(
                  _emailController.text,
                ),
                onChanged: (_) => setState(() {}),
              ),
              const SizedBox(height: PlatformSpacing.sm),
              _ValidatorRow(
                label: 'VN Hotline',
                controller: _hotlineController,
                isValid: PlatformInputValidators.isValidVietnameseHotline(
                  _hotlineController.text,
                ),
                onChanged: (_) => setState(() {}),
              ),
              const SizedBox(height: PlatformSpacing.sm),
              _ValidatorRow(
                label: 'VN Tax Code (MST)',
                controller: _mstController,
                isValid:
                    PlatformInputValidators.isValidVietnameseEnterpriseCode(
                      _mstController.text,
                    ),
                onChanged: (_) => setState(() {}),
              ),
              const SizedBox(height: PlatformSpacing.sm),
              _ValidatorRow(
                label: 'TOTP Code (6 digits)',
                controller: _totpController,
                isValid: PlatformInputValidators.isValidTotpCode(
                  _totpController.text,
                ),
                onChanged: (_) => setState(() {}),
              ),
            ],
          ),
        ),
      ],
    );
  }
}

class _ValidatorRow extends StatelessWidget {
  const new({
    required this.label,
    required this.controller,
    required this.isValid,
    required this.onChanged,
  });

  final String label;
  final TextEditingController controller;
  final bool isValid;
  final ValueChanged<String> onChanged;

  @override
  Widget build(BuildContext context) {
    final semantic =
        Theme.of(context).extension<PlatformSemanticColors>() ??
        PlatformSemanticColors.light;

    return Row(
      children: [
        Expanded(
          child: PlatformTextField(
            label: label,
            controller: controller,
            onChanged: onChanged,
          ),
        ),
        const SizedBox(width: PlatformSpacing.md),
        PlatformStatusBadge(
          label: isValid ? 'VALID' : 'INVALID',
          color: isValid ? semantic.success : semantic.danger,
        ),
      ],
    );
  }
}
