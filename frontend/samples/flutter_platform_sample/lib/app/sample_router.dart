import 'package:ducdang_platform/auth.dart';
import 'package:ducdang_platform/compliance_vn.dart';
import 'package:ducdang_platform/core.dart';
import 'package:ducdang_platform/design_system.dart';
import 'package:ducdang_platform/notifications.dart';
import 'package:ducdang_platform/payments.dart';
import 'package:flutter_bloc/flutter_bloc.dart';
import 'package:go_router/go_router.dart';
import 'package:material_ui/material_ui.dart';

/// Builds the standalone sample [ManagedGoRouter] (`<= 300` lines).
///
ManagedGoRouter createSampleRouter({
  required MoitComplianceMode moitMode,
  required LegalEntityProfile legalEntity,
  required SandboxPaymentRepository paymentRepo,
  required PaymentGatewayRegistry gatewayRegistry,
  required SandboxIapStoreAdapter iapAdapter,
  required SandboxNotificationRepository notifRepo,
  required SandboxNotificationLiveChannel notifChannel,
  required DeferredDeepLinkStore deepLinkStore,
  String initialLocation = '/',
}) {
  final complianceModule = ComplianceRouteModule(
    hubBuilder: (context) => LegalInformationHubView(
      mode: moitMode,
      entity: legalEntity,
      onOpenDisclosure: (type) => context.push(type.routePath),
    ),
    disclosureBuilder: (context, type) => FutureBuilder<PolicyDocument>(
      future: const BundledPolicyDocumentProvider().loadDocument(
        type,
        localeCode: 'en',
      ),
      builder: (context, snap) => snap.hasData
          ? PolicyDisclosureView(document: snap.data!, entity: legalEntity)
          : const Scaffold(body: Center(child: CircularProgressIndicator())),
    ),
  );

  final authModule = AuthRouteModule(
    loginBuilder: (context) => Scaffold(
      appBar: AppBar(title: const Text('Sandbox Sign In')),
      body: SingleChildScrollView(
        child: LoginView(
          onSignInWithEmail: (_, _) async {
            final pending = deepLinkStore.consumePendingRoute();
            if (context.mounted) context.go(pending ?? '/');
          },
          onSignInWithProvider: (_) {
            final pending = deepLinkStore.consumePendingRoute();
            context.go(pending ?? '/');
          },
          onOpenForgotPassword: () => context.push('/forgot-password'),
        ),
      ),
    ),
    passwordResetBuilder: (context) => Scaffold(
      appBar: AppBar(title: const Text('Reset Password')),
      body: PasswordResetView(
        onSubmitEmail: (_) async {},
      ),
    ),
  );

  final notificationsModule = NotificationsRouteModule(
    inboxBuilder: (context) => Scaffold(
      appBar: AppBar(title: const Text('Notifications Inbox')),
      body: FutureBuilder(
        future: notifRepo.getPage(),
        builder: (context, snap) => NotificationCenterPanel(
          state: snap.hasData
              ? AsyncViewState<List<NotificationItem>>(
                  status: AsyncStatus.success,
                  data: snap.data!.valueOrNull?.items ?? const [],
                )
              : const AsyncViewState<List<NotificationItem>>(
                  status: AsyncStatus.loading,
                ),
          onRetry: () {},
          onMarkRead: (id) => notifRepo.markRead(id),
          onDelete: (id) => notifRepo.deleteNotification(id),
        ),
      ),
    ),
  );

  final checkoutRoute = PlatformRouteDefinition(
    path: '/checkout',
    name: 'sample_checkout',
    pageBuilder: (context, _) => _SampleCheckoutPage(
      paymentRepo: paymentRepo,
      gatewayRegistry: gatewayRegistry,
    ),
  );

  final homeRoute = PlatformRouteDefinition(
    path: '/',
    name: 'sample_home',
    pageBuilder: (context, _) => _SampleHomeScreen(
      moitMode: moitMode,
      legalEntity: legalEntity,
      deepLinkStore: deepLinkStore,
    ),
  );

  return PlatformRouterFactory.create(
    initialLocation: initialLocation,
    modules: [complianceModule, authModule, notificationsModule],
    extraRoutes: [
      homeRoute.toGoRoute(notFoundBuilder: _notFound),
      checkoutRoute.toGoRoute(notFoundBuilder: _notFound),
    ],
    notFoundBuilder: _notFound,
  );
}

Widget _notFound(BuildContext _, GoRouterState _) =>
    const PlatformSystemFallbackView(
      title: 'Page not found',
      message: 'The requested sample route does not exist.',
    );

class _SampleCheckoutPage extends StatefulWidget {
  const _SampleCheckoutPage({
    required this.paymentRepo,
    required this.gatewayRegistry,
  });

  final SandboxPaymentRepository paymentRepo;
  final PaymentGatewayRegistry gatewayRegistry;

  @override
  State<_SampleCheckoutPage> createState() => _SampleCheckoutPageState();
}

class _SampleCheckoutPageState extends State<_SampleCheckoutPage> {
  late final CheckoutCubit _cubit;

  @override
  void initState() {
    super.initState();
    _cubit =
        CheckoutCubit(
          repository: widget.paymentRepo,
          registry: widget.gatewayRegistry,
          policy: const PaymentCheckoutPolicy(enableB2bInvoiceCapture: true),
        )..prepareQuote(
          itemId: 'pro',
          quantity: 1,
          providerId: 'SePay',
          currencyCode: 'VND',
        );
  }

  @override
  void dispose() {
    _cubit.close();
    super.dispose();
  }

  @override
  Widget build(BuildContext context) {
    return Scaffold(
      appBar: AppBar(title: const Text('Sandbox Checkout')),
      body: BlocBuilder<CheckoutCubit, CheckoutState>(
        bloc: _cubit,
        builder: (context, state) => SingleChildScrollView(
          padding: const EdgeInsets.all(16),
          child: CheckoutFlowView(
            state: state,
            enableB2bInvoice: true,
            onTermsChanged: (v) => _cubit.setTermsAccepted(accepted: v),
            onB2bInvoiceChanged: _cubit.setB2bInvoice,
            onSubmit: () => _cubit.submitOrder(isAnonymousUser: false),
            onCopyReference: (_) async {},
          ),
        ),
      ),
    );
  }
}

class _SampleHomeScreen extends StatelessWidget {
  const _SampleHomeScreen({
    required this.moitMode,
    required this.legalEntity,
    required this.deepLinkStore,
  });

  final MoitComplianceMode moitMode;
  final LegalEntityProfile legalEntity;
  final DeferredDeepLinkStore deepLinkStore;

  @override
  Widget build(BuildContext context) {
    return AdaptiveScaffold(
      title: const Text('Platform Sample'),
      selectedIndex: 0,
      onDestinationSelected: (idx) {
        if (idx == 1) context.push('/legal');
      },
      actions: [
        IconButton(
          tooltip: 'Toggle theme',
          icon: const Icon(Icons.brightness_6_outlined),
          onPressed: () {
            final cubit = context.read<ThemeCubit>();
            cubit.setThemeMode(
              cubit.state.themeMode == ThemeMode.dark
                  ? ThemeMode.light
                  : ThemeMode.dark,
            );
          },
        ),
        IconButton(
          tooltip: 'Switch language',
          icon: const Icon(Icons.translate_outlined),
          onPressed: () {
            final cubit = context.read<LocaleCubit>();
            cubit.setLanguage(
              cubit.state.language == SupportedLanguage.english
                  ? SupportedLanguage.vietnamese
                  : SupportedLanguage.english,
            );
          },
        ),
        NotificationBell(
          unreadCount: 1,
          onPressed: () => context.push('/notifications'),
        ),
      ],
      destinations: const [
        AdaptiveDestination(icon: Icons.home_outlined, label: 'Home'),
        AdaptiveDestination(icon: Icons.gavel_outlined, label: 'Legal'),
      ],
      drawerLegalFooter: MoitCompactLegalEntry(
        onTap: () => context.push('/legal'),
      ),
      railLegalAction: IconButton(
        tooltip: 'Legal & Info',
        icon: const Icon(Icons.gavel_outlined),
        onPressed: () => context.push('/legal'),
      ),
      body: CanonicalConstrainedFeed(
        footer: MoitLegalFooter(
          mode: moitMode,
          entity: legalEntity,
          onOpenDisclosure: (type) => context.push(type.routePath),
        ),
        children: [
          PlatformCard(
            child: Column(
              crossAxisAlignment: CrossAxisAlignment.stretch,
              children: [
                Text(
                  'Self-Contained Sandbox Starter',
                  style: Theme.of(context).textTheme.headlineSmall,
                ),
                const SizedBox(height: 8),
                const Text(
                  'Demonstrates white-label Material 3, Firebase Auth + 2FA, '
                  '3-state MoIT compliance, exact Money checkout, IAP, and notifications.',
                ),
                const SizedBox(height: 16),
                Wrap(
                  spacing: 8,
                  runSpacing: 8,
                  children: [
                    PlatformButton(
                      label: 'Sandbox Sign In',
                      onPressed: () {
                        deepLinkStore.setPendingRoute('/notifications');
                        context.push('/login');
                      },
                    ),
                    PlatformButton(
                      label: 'Sandbox Checkout',
                      variant: PlatformButtonVariant.secondary,
                      onPressed: () => context.push('/checkout'),
                    ),
                    PlatformButton(
                      label: 'Notifications Inbox',
                      variant: PlatformButtonVariant.secondary,
                      onPressed: () => context.push('/notifications'),
                    ),
                    PlatformButton(
                      label: 'View Terms (Public)',
                      variant: PlatformButtonVariant.text,
                      onPressed: () => context.push('/legal/terms'),
                    ),
                  ],
                ),
              ],
            ),
          ),
        ],
      ),
    );
  }
}
