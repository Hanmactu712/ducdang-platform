import 'package:ducdang_platform/ducdang_platform.dart';
import 'package:flutter_bloc/flutter_bloc.dart';
import 'package:go_router/go_router.dart';
import 'package:material_ui/material_ui.dart';

import '../showcase_services.dart';
import '../widgets/showcase_section.dart';

/// Showcases `auth.dart`: all 7 views, 7 widgets/dialogs/banners, and guards.
class AuthPage extends StatefulWidget {
  /// Creates an [AuthPage].
  const new({required this.services, super.key});

  /// Shared sandbox services.
  final ShowcaseServices services;

  @override
  State<AuthPage> createState() => _AuthPageState();
}

class _AuthPageState extends State<AuthPage> {
  MfaPolicy _mfaPolicy = MfaPolicy.optional;
  String _selectedFactorUid = 'totp-demo-1';
  String _guardPath = '/payments';
  bool _pendingChallenge = false;
  bool _deletionGuard = true;

  @override
  Widget build(BuildContext context) {
    final semantic =
        Theme.of(context).extension<PlatformSemanticColors>() ??
        PlatformSemanticColors.light;

    return BlocBuilder<AuthCubit, AuthState>(
      builder: (context, authState) {
        final account = authState.account;
        final evaluator = AuthGuardEvaluator(
          mfaPolicy: _mfaPolicy,
          enablePendingDeletionGuard: _deletionGuard,
          routes: const AuthGuardRoutes(
            login: '/preview/auth/login',
            emailVerification: '/preview/auth/verify-email',
            mfaEnrollment: '/preview/auth/mfa-enroll',
            mfaChallenge: '/preview/auth/mfa-challenge',
            permanentAccountRequired: '/preview/auth/login',
          ),
        );
        final decision = evaluator.evaluate(
          currentPath: _guardPath,
          currentUri: _guardPath,
          isAuthenticated: authState.status == AuthStatus.authenticated,
          isVerifyingSession: authState.status == AuthStatus.verifying,
          hasPendingMfaChallenge: _pendingChallenge,
          account: account,
        );

        final demoFactors = account?.enrolledFactors.isNotEmpty == true
            ? account!.enrolledFactors
            : const <MfaFactorInfo>[
                MfaFactorInfo(
                  uid: 'totp-demo-1',
                  factorType: MfaFactorType.totp,
                  displayName: 'Authenticator App',
                ),
                MfaFactorInfo(
                  uid: 'sms-demo-1',
                  factorType: MfaFactorType.sms,
                  displayName: 'SMS Backup (••••4567)',
                ),
              ];

        return CanonicalConstrainedFeed(
          maxWidth: 1080,
          children: [
            // 1. Session State Simulator
            ShowcaseSection(
              title: 'Sandbox Session State Simulator',
              subtitle:
                  'Switch AuthAccount presets instantly to test guards, banners, '
                  'and views without Firebase credentials.',
              barrelTag: 'auth.dart',
              child: Column(
                crossAxisAlignment: CrossAxisAlignment.start,
                children: [
                  Wrap(
                    spacing: PlatformSpacing.sm,
                    runSpacing: PlatformSpacing.sm,
                    children: [
                      PlatformButton(
                        label: 'Sign Out',
                        variant: PlatformButtonVariant.secondary,
                        onPressed: () => widget.services.authCubit.signOut(),
                      ),
                      PlatformButton(
                        label: 'Guest (Anon)',
                        variant: PlatformButtonVariant.secondary,
                        onPressed: () =>
                            widget.services.authRepository.setSimulatedAccount(
                              widget.services.authRepository.buildSampleAccount(
                                isAnonymous: true,
                                withMfa: false,
                              ),
                            ),
                      ),
                      PlatformButton(
                        label: 'Unverified Email',
                        variant: PlatformButtonVariant.secondary,
                        onPressed: () =>
                            widget.services.authRepository.setSimulatedAccount(
                              widget.services.authRepository.buildSampleAccount(
                                emailVerified: false,
                                withMfa: false,
                              ),
                            ),
                      ),
                      PlatformButton(
                        label: 'Verified + 2FA',
                        onPressed: () =>
                            widget.services.authRepository.setSimulatedAccount(
                              widget.services.authRepository
                                  .buildSampleAccount(),
                            ),
                      ),
                      PlatformButton(
                        label: 'Pending Deletion',
                        variant: PlatformButtonVariant.danger,
                        onPressed: () =>
                            widget.services.authRepository.setSimulatedAccount(
                              widget.services.authRepository.buildSampleAccount(
                                pendingDeletion: true,
                              ),
                            ),
                      ),
                    ],
                  ),
                  const SizedBox(height: PlatformSpacing.md),
                  ShowcaseKeyValue(
                    label: 'Status',
                    value: authState.status.name,
                    monospace: true,
                  ),
                  ShowcaseKeyValue(
                    label: 'Account',
                    value: account == null
                        ? '(signed out)'
                        : '${account.displayName} (${account.maskedIdentifier}) '
                              'anon=${account.isAnonymous} '
                              'verified=${account.emailVerified} '
                              'factors=${account.enrolledFactors.length} '
                              'deletion=${account.deletionStatus.name}',
                    monospace: true,
                  ),
                ],
              ),
            ),
            const SizedBox(height: PlatformSpacing.lg),

            // 2. AuthGuardEvaluator Inspector
            ShowcaseSection(
              title: 'AuthGuardEvaluator Decision Matrix',
              subtitle:
                  'Live priority evaluator covering public legal routes, MFA, '
                  'email verification, anonymous gating, and pending deletion.',
              barrelTag: 'auth.dart',
              child: Column(
                crossAxisAlignment: CrossAxisAlignment.start,
                children: [
                  Wrap(
                    spacing: PlatformSpacing.sm,
                    runSpacing: PlatformSpacing.sm,
                    children: [
                      for (final path in const <String>[
                        '/payments',
                        '/settings/admin',
                        '/legal/privacy',
                      ])
                        ChoiceChip(
                          label: Text(path),
                          selected: _guardPath == path,
                          onSelected: (_) => setState(() => _guardPath = path),
                        ),
                      FilterChip(
                        label: Text('MFA: ${_mfaPolicy.name}'),
                        selected: _mfaPolicy == MfaPolicy.mandatory,
                        onSelected: (v) => setState(
                          () => _mfaPolicy = v
                              ? MfaPolicy.mandatory
                              : MfaPolicy.optional,
                        ),
                      ),
                      FilterChip(
                        label: const Text('Pending Challenge'),
                        selected: _pendingChallenge,
                        onSelected: (v) =>
                            setState(() => _pendingChallenge = v),
                      ),
                      FilterChip(
                        label: const Text('Deletion Guard'),
                        selected: _deletionGuard,
                        onSelected: (v) => setState(() => _deletionGuard = v),
                      ),
                    ],
                  ),
                  const SizedBox(height: PlatformSpacing.sm),
                  PlatformBanner(
                    tone: decision is AllowAccess || decision == null
                        ? PlatformBannerTone.success
                        : PlatformBannerTone.warning,
                    message:
                        'Decision for "$_guardPath": '
                        '${decision?.runtimeType ?? "NoRedirect (already on target)"}',
                  ),
                ],
              ),
            ),
            const SizedBox(height: PlatformSpacing.lg),

            // 3. All 7 Auth Views
            ShowcaseSection(
              title: 'Full-Screen Auth & MFA Views (7)',
              subtitle:
                  'Launch any view as a full route backed by SandboxAuthRepository '
                  '(demo OTP code: 123456).',
              barrelTag: 'auth.dart',
              child: Wrap(
                spacing: PlatformSpacing.sm,
                runSpacing: PlatformSpacing.sm,
                children: [
                  PlatformButton(
                    label: 'LoginView',
                    icon: Icons.login,
                    onPressed: () => context.push('/preview/auth/login'),
                  ),
                  PlatformButton(
                    label: 'RegisterView',
                    variant: PlatformButtonVariant.secondary,
                    onPressed: () => context.push('/preview/auth/register'),
                  ),
                  PlatformButton(
                    label: 'PasswordResetView',
                    variant: PlatformButtonVariant.secondary,
                    onPressed: () => context.push('/preview/auth/reset'),
                  ),
                  PlatformButton(
                    label: 'EmailVerificationGateView',
                    variant: PlatformButtonVariant.secondary,
                    onPressed: () => context.push('/preview/auth/verify-email'),
                  ),
                  PlatformButton(
                    label: 'MfaChallengeView',
                    variant: PlatformButtonVariant.secondary,
                    onPressed: () =>
                        context.push('/preview/auth/mfa-challenge'),
                  ),
                  PlatformButton(
                    label: 'MfaEnrollmentView',
                    variant: PlatformButtonVariant.secondary,
                    onPressed: () => context.push('/preview/auth/mfa-enroll'),
                  ),
                  PlatformButton(
                    label: 'MfaManagementView',
                    variant: PlatformButtonVariant.secondary,
                    onPressed: () => context.push('/preview/auth/mfa-manage'),
                  ),
                ],
              ),
            ),
            const SizedBox(height: PlatformSpacing.lg),

            // 4. All 7 Auth Widgets, Banners, Sheets & Dialogs
            ShowcaseSection(
              title: 'Auth Widgets, Banners, Sheets & Dialogs (7)',
              subtitle:
                  'AuthProviderButtonStack, MfaFactorPicker, PendingDeletionBanner, '
                  'SessionVerificationBanner, AccountLinkingSheet, ReauthDialog, '
                  'SessionExpiredDialog.',
              barrelTag: 'auth.dart',
              child: Column(
                crossAxisAlignment: CrossAxisAlignment.stretch,
                children: [
                  const SessionVerificationBanner(),
                  const SizedBox(height: PlatformSpacing.sm),
                  PendingDeletionBanner(
                    message: 'Your sandbox account is scheduled for deletion in 14 days.',
                    onRestore: () => PlatformSnackBar.show(
                      context,
                      'Account restoration simulated.',
                    ),
                  ),
                  const SizedBox(height: PlatformSpacing.md),
                  Text(
                    'AuthProviderButtonStack',
                    style: Theme.of(context).textTheme.titleSmall,
                  ),
                  const SizedBox(height: PlatformSpacing.xs),
                  AuthProviderButtonStack(
                    providers: const <AuthProviderType>{
                      AuthProviderType.google,
                      AuthProviderType.apple,
                      AuthProviderType.facebook,
                    },
                    onProviderSelected: (provider) async {
                      await widget.services.authCubit.signInWithProvider(
                        provider,
                      );
                      if (context.mounted) {
                        PlatformSnackBar.show(
                          context,
                          'Signed in with ${provider.name} (sandbox)',
                        );
                      }
                    },
                  ),
                  const SizedBox(height: PlatformSpacing.md),
                  Text(
                    'MfaFactorPicker',
                    style: Theme.of(context).textTheme.titleSmall,
                  ),
                  const SizedBox(height: PlatformSpacing.xs),
                  MfaFactorPicker(
                    factors: demoFactors,
                    selectedFactorUid: _selectedFactorUid,
                    onSelected: (factor) =>
                        setState(() => _selectedFactorUid = factor.uid),
                  ),
                  const SizedBox(height: PlatformSpacing.sm),
                  ShowcaseKeyValue(
                    label: 'Selected Factor',
                    value: _selectedFactorUid,
                    monospace: true,
                  ),
                  const SizedBox(height: PlatformSpacing.md),
                  Wrap(
                    spacing: PlatformSpacing.sm,
                    runSpacing: PlatformSpacing.sm,
                    children: [
                      PlatformButton(
                        label: 'AccountLinkingSheet',
                        variant: PlatformButtonVariant.secondary,
                        onPressed: () => showModalBottomSheet<void>(
                          context: context,
                          builder: (sheetCtx) => AccountLinkingSheet(
                            providers: const <AuthProviderType>[
                              AuthProviderType.google,
                              AuthProviderType.apple,
                            ],
                            onLinkProvider: (provider) async {
                              await widget.services.authCubit.linkWithProvider(
                                provider,
                              );
                              if (sheetCtx.mounted) Navigator.pop(sheetCtx);
                            },
                          ),
                        ),
                      ),
                      PlatformButton(
                        label: 'ReauthDialog',
                        variant: PlatformButtonVariant.secondary,
                        onPressed: () => showDialog<void>(
                          context: context,
                          builder: (dialogCtx) => ReauthDialog(
                            onReauthenticate: () async {
                              await widget.services.authRepository
                                  .reauthenticateWithPassword('sandbox');
                              if (dialogCtx.mounted) Navigator.pop(dialogCtx);
                              if (context.mounted) {
                                PlatformSnackBar.show(
                                  context,
                                  'Re-authenticated (sandbox).',
                                );
                              }
                            },
                          ),
                        ),
                      ),
                      PlatformButton(
                        label: 'SessionExpiredDialog',
                        variant: PlatformButtonVariant.danger,
                        onPressed: () => showDialog<void>(
                          context: context,
                          builder: (dialogCtx) => SessionExpiredDialog(
                            onSignInAgain: () {
                              Navigator.pop(dialogCtx);
                              context.push('/preview/auth/login');
                            },
                          ),
                        ),
                      ),
                    ],
                  ),
                  const SizedBox(height: PlatformSpacing.sm),
                  Text(
                    'All actions run offline against SandboxAuthRepository.',
                    style: Theme.of(context).textTheme.bodySmall?.copyWith(
                      color: semantic.info,
                    ),
                  ),
                ],
              ),
            ),
          ],
        );
      },
    );
  }
}
