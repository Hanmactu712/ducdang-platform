import 'package:ducdang_platform/ducdang_platform.dart';
import 'package:flutter_bloc/flutter_bloc.dart';
import 'package:go_router/go_router.dart';
import 'package:material_ui/material_ui.dart';

import '../pages/auth_page.dart';
import '../pages/compliance_page.dart';
import '../pages/core_page.dart';
import '../pages/design_system_page.dart';
import '../pages/notifications_page.dart';
import '../pages/observability_page.dart';
import '../pages/overview_page.dart';
import '../pages/payments_page.dart';
import '../pages/security_page.dart';
import '../showcase_services.dart';
import 'showcase_shell.dart';

/// Builds the lifecycle-managed [ManagedGoRouter] powering the showcase app.
ManagedGoRouter buildShowcaseRouter(ShowcaseServices services) {
  return PlatformRouterFactory.create(
    initialLocation: '/overview',
    observers: <NavigatorObserver>[services.navigationObserver],
    notFoundBuilder: (context, state) => Scaffold(
      appBar: AppBar(title: const Text('Not Found')),
      body: PlatformSystemFallbackView(
        title: 'Route Not Found',
        message: 'No showcase screen is registered for "${state.uri}".',
        icon: Icons.explore_off_outlined,
        actionLabel: 'Back to Overview',
        onAction: () => context.go('/overview'),
      ),
    ),
    extraRoutes: <RouteBase>[
      GoRoute(
        path: '/',
        redirect: (_, _) => '/overview',
      ),
      ShellRoute(
        builder: (context, state, child) => ShowcaseShell(
          services: services,
          currentPath: state.uri.path,
          child: child,
        ),
        routes: <RouteBase>[
          GoRoute(
            path: '/overview',
            builder: (context, state) => OverviewPage(services: services),
          ),
          GoRoute(
            path: '/design',
            builder: (context, state) => DesignSystemPage(services: services),
          ),
          GoRoute(
            path: '/core',
            builder: (context, state) => CorePage(services: services),
          ),
          GoRoute(
            path: '/security',
            builder: (context, state) => SecurityPage(services: services),
          ),
          GoRoute(
            path: '/auth',
            builder: (context, state) => AuthPage(services: services),
          ),
          GoRoute(
            path: '/compliance',
            builder: (context, state) => CompliancePage(services: services),
          ),
          GoRoute(
            path: '/payments',
            builder: (context, state) => PaymentsPage(services: services),
          ),
          GoRoute(
            path: '/notifications',
            builder: (context, state) => NotificationsPage(services: services),
          ),
          GoRoute(
            path: '/observability',
            builder: (context, state) => ObservabilityPage(services: services),
          ),
        ],
      ),

      // Layout & Appearance full-screen previews
      GoRoute(
        path: '/preview/appearance',
        builder: (context, state) => Scaffold(
          appBar: AppBar(title: const Text('AppearanceSettingsView')),
          body: const AppearanceSettingsView(),
        ),
      ),
      GoRoute(
        path: '/preview/layout/split-auth',
        builder: (context, state) => Scaffold(
          appBar: AppBar(title: const Text('CanonicalSplitAuthLayout')),
          body: CanonicalSplitAuthLayout(
            brandPanel: Container(
              color: Theme.of(context).colorScheme.primaryContainer,
              alignment: Alignment.center,
              padding: const EdgeInsets.all(PlatformSpacing.xl),
              child: Text(
                'ducdang_platform\nBrand Panel',
                textAlign: TextAlign.center,
                style: Theme.of(context).textTheme.headlineMedium,
              ),
            ),
            form: Padding(
              padding: const EdgeInsets.all(PlatformSpacing.lg),
              child: LoginView(
                onSignInWithEmail: (email, password) =>
                    services.authCubit.signInWithEmail(email, password),
              ),
            ),
            footer: MoitCompactLegalEntry(
              onTap: () => context.push('/preview/legal'),
            ),
          ),
        ),
      ),
      GoRoute(
        path: '/preview/layout/three-pane',
        builder: (context, state) => Scaffold(
          appBar: AppBar(title: const Text('CanonicalThreePaneCanvas')),
          body: CanonicalThreePaneCanvas(
            leftPane: Container(
              color: Theme.of(context).colorScheme.surfaceContainerLow,
              alignment: Alignment.center,
              child: const Text('Left Pane\n(Filters / Tree)'),
            ),
            centerPane: const Center(
              child: Text('Center Pane\n(Primary Workspace)'),
            ),
            rightPane: Container(
              color: Theme.of(context).colorScheme.surfaceContainerLow,
              alignment: Alignment.center,
              child: const Text('Right Pane\n(Inspector / Context)'),
            ),
          ),
        ),
      ),

      // Auth full-screen previews (all 7 views)
      GoRoute(
        path: '/preview/auth/login',
        builder: (context, state) => Scaffold(
          appBar: AppBar(title: const Text('LoginView')),
          body: BlocBuilder<AuthCubit, AuthState>(
            builder: (context, authState) => LoginView(
              isBusy: authState.isBusy,
              errorMessage: authState.failure?.message,
              onSignInWithEmail: (email, password) async {
                await services.authCubit.signInWithEmail(email, password);
                if (context.mounted &&
                    services.authCubit.state.status ==
                        AuthStatus.authenticated) {
                  PlatformSnackBar.show(context, 'Signed in (sandbox)');
                  context.pop();
                }
              },
              onSignInWithProvider: (provider) async {
                await services.authCubit.signInWithProvider(provider);
                if (context.mounted) context.pop();
              },
              onContinueAsGuest: () async {
                await services.authCubit.signInAnonymously();
                if (context.mounted) context.pop();
              },
              onOpenRegister: () => context.push('/preview/auth/register'),
              onOpenForgotPassword: () => context.push('/preview/auth/reset'),
            ),
          ),
        ),
      ),
      GoRoute(
        path: '/preview/auth/register',
        builder: (context, state) => Scaffold(
          appBar: AppBar(title: const Text('RegisterView')),
          body: RegisterView(
            onRegister: (email, password) async {
              await services.authCubit.signUpWithEmail(email, password);
              if (context.mounted) {
                PlatformSnackBar.show(context, 'Account registered (sandbox)');
              }
            },
            onBackToLogin: () => context.pop(),
          ),
        ),
      ),
      GoRoute(
        path: '/preview/auth/reset',
        builder: (context, state) => Scaffold(
          appBar: AppBar(title: const Text('PasswordResetView')),
          body: PasswordResetView(
            onSubmitEmail: (email) async {
              final res = await services.authCubit.sendPasswordResetEmail(
                email,
              );
              if (context.mounted) {
                PlatformSnackBar.show(
                  context,
                  res.isOk
                      ? 'Password reset email simulated.'
                      : res.errorOrNull?.message ?? 'Invalid email',
                );
              }
            },
          ),
        ),
      ),
      GoRoute(
        path: '/preview/auth/verify-email',
        builder: (context, state) => Scaffold(
          appBar: AppBar(title: const Text('EmailVerificationGateView')),
          body: EmailVerificationGateView(
            maskedEmail:
                services.authCubit.state.account?.maskedIdentifier ??
                'd***@example.com',
            onResendVerification: () async {
              await services.authCubit.sendEmailVerification();
              if (context.mounted) {
                PlatformSnackBar.show(
                  context,
                  'Verification email resent (sandbox).',
                );
              }
            },
            onRefreshStatus: () {
              services.authRepository.setSimulatedAccount(
                services.authRepository.buildSampleAccount(),
              );
              PlatformSnackBar.show(
                context,
                'Email marked verified (sandbox).',
              );
            },
            onSignOut: () => services.authCubit.signOut(),
          ),
        ),
      ),
      GoRoute(
        path: '/preview/auth/mfa-challenge',
        builder: (context, state) => Scaffold(
          appBar: AppBar(title: const Text('MfaChallengeView')),
          body: BlocBuilder<MfaCubit, MfaState>(
            builder: (context, mfaState) => MfaChallengeView(
              enrolledFactors: mfaState.enrolledFactors.isNotEmpty
                  ? mfaState.enrolledFactors
                  : const <MfaFactorInfo>[
                      MfaFactorInfo(
                        uid: 'totp-demo-1',
                        factorType: MfaFactorType.totp,
                        displayName: 'Authenticator App',
                      ),
                    ],
              errorMessage: mfaState.failure?.message,
              onVerifyCode: (factorUid, code) async {
                await services.mfaCubit.resolveChallenge(
                  factorUid: factorUid,
                  code: code,
                );
                if (context.mounted &&
                    services.mfaCubit.state.failure == null) {
                  PlatformSnackBar.show(context, 'MFA challenge passed.');
                  context.pop();
                }
              },
              onStartSmsChallenge: (factorUid) =>
                  services.mfaCubit.startSmsChallenge(factorUid),
            ),
          ),
        ),
      ),
      GoRoute(
        path: '/preview/auth/mfa-enroll',
        builder: (context, state) => Scaffold(
          appBar: AppBar(title: const Text('MfaEnrollmentView')),
          body: MfaEnrollmentView(
            setup: const TotpEnrollmentSetup(
              secretKey: 'JBSWY3DPEHPK3PXP',
              otpAuthUri: 'otpauth://totp/DucDangPlatform:demo@sandbox?secret=JBSWY3DPEHPK3PXP&issuer=DucDangPlatform',
              sessionHandle: 'sandbox-totp-session',
            ),
            onCopySecret: (_) async => PlatformSnackBar.show(
              context,
              'Secret key copied (sandbox).',
            ),
            onConfirmCode: (code) async {
              final res = await services.authRepository.confirmTotpEnrollment(
                const TotpEnrollmentSetup(
                  secretKey: 'JBSWY3DPEHPK3PXP',
                  otpAuthUri: 'otpauth://totp/DucDangPlatform:demo@sandbox?secret=JBSWY3DPEHPK3PXP&issuer=DucDangPlatform',
                  sessionHandle: 'sandbox-totp-session',
                ),
                code,
              );
              if (context.mounted) {
                PlatformSnackBar.show(
                  context,
                  res.isOk
                      ? '2FA enrolled! Use demo code 123456.'
                      : res.errorOrNull?.message ?? 'Invalid code',
                );
              }
            },
          ),
        ),
      ),
      GoRoute(
        path: '/preview/auth/mfa-manage',
        builder: (context, state) => Scaffold(
          appBar: AppBar(title: const Text('MfaManagementView')),
          body: BlocBuilder<MfaCubit, MfaState>(
            builder: (context, mfaState) => MfaManagementView(
              enrolledFactors: mfaState.enrolledFactors,
              onEnrollTotp: () => context.push('/preview/auth/mfa-enroll'),
              onUnenrollFactor: (uid) async {
                await services.mfaCubit.unenrollFactor(uid);
                if (context.mounted) {
                  PlatformSnackBar.show(context, 'Factor $uid removed.');
                }
              },
            ),
          ),
        ),
      ),

      // Compliance VN full-screen previews
      GoRoute(
        path: '/preview/legal',
        builder: (context, state) => Scaffold(
          appBar: AppBar(title: const Text('LegalInformationHubView')),
          body: LegalInformationHubView(
            mode: MoitComplianceMode.approved,
            entity: services.sampleEntity,
            onOpenDisclosure: (type) =>
                context.push('/preview/legal/${type.name}'),
          ),
        ),
      ),
      GoRoute(
        path: '/preview/legal/:type',
        builder: (context, state) {
          final typeName = state.pathParameters['type'];
          final type = DisclosureType.values.firstWhere(
            (t) => t.name == typeName,
            orElse: () => DisclosureType.generalTerms,
          );
          return FutureBuilder<PolicyDocument>(
            future: services.policyProvider.loadDocument(
              type,
              localeCode: services.localeCubit.state.language.languageCode,
            ),
            builder: (context, snapshot) {
              if (!snapshot.hasData) {
                return Scaffold(
                  appBar: AppBar(title: Text(type.defaultTitle)),
                  body: const Center(child: CircularProgressIndicator()),
                );
              }
              return PolicyDisclosureView(
                document: snapshot.data!,
                entity: services.sampleEntity,
              );
            },
          );
        },
      ),

      // Payments & IAP full-screen previews
      GoRoute(
        path: '/preview/checkout',
        builder: (context, state) => Scaffold(
          appBar: AppBar(title: const Text('CheckoutFlowView')),
          body: BlocBuilder<CheckoutCubit, CheckoutState>(
            builder: (context, checkoutState) => CheckoutFlowView(
              state: checkoutState,
              enableB2bInvoice: true,
              onTermsChanged: (v) =>
                  services.checkoutCubit.setTermsAccepted(accepted: v),
              onB2bInvoiceChanged: services.checkoutCubit.setB2bInvoice,
              onSubmit: () => services.checkoutCubit.submitOrder(
                isAnonymousUser: false,
                policyVersions: const <DisclosureType, String>{
                  DisclosureType.generalTerms: '1.0.0',
                  DisclosureType.refundAndReturnPolicy: '1.0.0',
                },
              ),
              onCopyReference: (_) async => PlatformSnackBar.show(
                context,
                'Reference copied (sandbox).',
              ),
              onOpenRefundPolicy: () =>
                  context.push('/preview/legal/refundAndReturnPolicy'),
            ),
          ),
        ),
      ),
      GoRoute(
        path: '/preview/iap',
        builder: (context, state) => Scaffold(
          appBar: AppBar(title: const Text('IapStoreView')),
          body: BlocBuilder<IapCubit, IapState>(
            builder: (context, iapState) => IapStoreView(
              products: iapState.products,
              onBuy: (product) async {
                await services.iapCubit.buy(product);
                if (context.mounted) {
                  PlatformSnackBar.show(
                    context,
                    'Purchased ${product.title} (sandbox).',
                  );
                }
              },
              onRestore: () async {
                await services.iapCubit.restorePurchases();
                if (context.mounted) {
                  PlatformSnackBar.show(
                    context,
                    'Purchases restored (sandbox).',
                  );
                }
              },
            ),
          ),
        ),
      ),
      GoRoute(
        path: '/preview/orders',
        builder: (context, state) => Scaffold(
          appBar: AppBar(title: const Text('OrderHistoryView')),
          body: FutureBuilder<Result<List<PaymentOrder>, PaymentFailure>>(
            future: services.paymentRepository.getOrderHistory(),
            builder: (context, snapshot) {
              final orders =
                  snapshot.data?.valueOrNull ?? const <PaymentOrder>[];
              return OrderHistoryView(
                orders: orders,
                onSelectOrder: (order) {
                  services.orderTrackingCubit.loadAndWatch(order.orderId);
                  context.push('/preview/receipt');
                },
              );
            },
          ),
        ),
      ),
      GoRoute(
        path: '/preview/receipt',
        builder: (context, state) => Scaffold(
          appBar: AppBar(title: const Text('OrderReceiptView')),
          body: BlocBuilder<OrderTrackingCubit, OrderTrackingState>(
            builder: (context, tracking) {
              final order =
                  tracking.order ?? services.checkoutCubit.state.order;
              if (order == null) {
                return const PlatformEmptyState(
                  title: 'No order yet',
                  subtitle:
                      'Submit a sandbox order inside CheckoutFlowView first.',
                );
              }
              return OrderReceiptView(
                order: order,
                onOpenRefundPolicy: () =>
                    context.push('/preview/legal/refundAndReturnPolicy'),
              );
            },
          ),
        ),
      ),

      // Notifications full-screen preview
      GoRoute(
        path: '/preview/devices',
        builder: (context, state) => Scaffold(
          appBar: AppBar(title: const Text('ConnectedDevicesView')),
          body:
              BlocBuilder<
                ConnectedDevicesCubit,
                AsyncViewState<List<ConnectedPushDevice>>
              >(
                builder: (context, devicesState) => ConnectedDevicesView(
                  state: devicesState,
                  onRetry: services.connectedDevicesCubit.load,
                  onRemoveDevice: services.connectedDevicesCubit.removeDevice,
                ),
              ),
        ),
      ),
    ],
  );
}
