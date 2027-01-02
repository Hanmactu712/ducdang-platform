import 'dart:async';

import 'package:ducdang_platform/ducdang_platform.dart';

import 'sandbox/sandbox_auth_repository.dart';

/// Shared sandbox service registry wired once for the entire example app.
///
/// Every capability uses offline, deterministic adapters so the showcase runs
/// with zero backend or Firebase configuration.
class ShowcaseServices {
  /// Creates and initializes a [ShowcaseServices] instance.
  factory create() {
    final logSink = RingBufferLogSink(capacity: 120);
    final monitoringSink = RingBufferMonitoringSink(capacity: 120);
    final crashlyticsSink = FirebaseCrashlyticsMonitoringSink(
      isWebOverride: true,
    )..addBreadcrumb('showcase-init');

    final logger = PlatformLogger(
      name: 'showcase',
      sinks: <LogSink>[logSink],
      correlationIdProvider: () => 'corr-showcase-01',
      traceIdProvider: () => TraceContextGenerator.generate().traceId,
    );

    final monitoring =
        MonitoringFacade(
            sinks: <MonitoringSink>[monitoringSink, crashlyticsSink],
          )
          ..setUserId('pseudo-showcase-user')
          ..addBreadcrumb('app-boot');

    final startupTracker = StartupPerformanceTracker()..mark('main_start');

    final vault = InMemorySecureStorageVault();
    final deferredDeepLinkStore = InMemoryDeferredDeepLinkStore();
    final sessionLifecycle = SessionLifecycleNotifier();
    const redirectPolicy = RedirectSafetyPolicy(
      allowedExactPaths: <String>{
        '/overview',
        '/design',
        '/core',
        '/security',
        '/auth',
        '/compliance',
        '/payments',
        '/notifications',
        '/observability',
      },
      allowedPrefixes: <String>['/preview/legal/', '/orders/'],
      disallowedPaths: <String>{'/login'},
      defaultDestination: '/overview',
    );
    const secureUrlHelper = SecureUrlHelper(
      safetyPolicy: redirectPolicy,
    );
    final clipboardService = DefaultPlatformClipboardService(
      disallowedValuesProvider: () => const <String>['secret@private.local'],
    );
    const mediaExportService = DefaultMediaExportService();
    final screenProtectionService = MethodChannelScreenProtectionService(
      isWebOverride: true,
    );

    final authRepository = SandboxAuthRepository();
    final localAuthAdapter = SandboxLocalAuthAdapter();
    final authCubit = AuthCubit(
      repository: authRepository,
      lifecycleNotifier: sessionLifecycle,
      deferredDeepLinkStore: deferredDeepLinkStore,
    );
    final mfaCubit = MfaCubit(repository: authRepository);

    final paymentRepository = SandboxPaymentRepository();
    final iapAdapter = SandboxIapStoreAdapter();
    final gatewayRegistry = PaymentGatewayRegistry()
      ..register(const VnPayGatewayAdapter())
      ..register(const SePayGatewayAdapter())
      ..register(const StripeGatewayAdapter());
    final checkoutCubit = CheckoutCubit(
      repository: paymentRepository,
      registry: gatewayRegistry,
      policy: const PaymentCheckoutPolicy(enableB2bInvoiceCapture: true),
    );
    final orderTrackingCubit = OrderTrackingCubit(
      repository: paymentRepository,
    );
    final iapCubit = IapCubit(
      storeAdapter: iapAdapter,
      verificationPort: iapAdapter,
    );

    final notificationRepository = SandboxNotificationRepository();
    final notificationLiveChannel = SandboxNotificationLiveChannel();
    final unreadCountCubit = UnreadCountCubit(
      repository: notificationRepository,
      liveChannel: notificationLiveChannel,
      pollingInterval: const Duration(seconds: 15),
    );
    final notificationCenterCubit = NotificationCenterCubit(
      repository: notificationRepository,
    );
    final notificationPreferencesCubit = NotificationPreferencesCubit(
      repository: notificationRepository,
    );
    final connectedDevicesCubit = ConnectedDevicesCubit(
      repository: notificationRepository,
    );

    final policyProvider = BundledPolicyDocumentProvider(
      loader: (type, localeCode, storeSafeMobile) async {
        final isVi = localeCode == 'vi';
        final safeNote = storeSafeMobile
            ? '\n\n> **Store-safe mobile variant:** Third-party web checkout references are omitted.'
            : '';
        return PolicyDocument(
          type: type,
          localeCode: localeCode,
          title: isVi ? '${type.defaultTitle} (VI)' : type.defaultTitle,
          version: '1.0.0',
          effectiveDateIso: '2026-12-27',
          isStoreSafeVariant: storeSafeMobile,
          needsLegalReview: true,
          markdownBody:
              '# ${type.defaultTitle}\n\n'
              'Sample **${localeCode.toUpperCase()}** disclosure document for '
              '`ducdang_platform` showcase demonstration.\n\n'
              '- Route: `${type.routePath}`\n'
              '- Publicly accessible without auth/2FA/inactivity guards.\n'
              '- Rendered safely as sanitized Markdown.$safeNote',
        );
      },
    );
    final policyDocumentCubit = PolicyDocumentCubit(provider: policyProvider);

    final sampleEntity = LegalEntityProfile(
      legalName: 'DucDang Platform Sandbox Co., Ltd.',
      enterpriseCode: '0123456789',
      issuedDate: '2024-06-15',
      issuingAuthority: 'Hanoi Department of Planning and Investment',
      registeredAddress: '123 Sandbox Avenue, Cau Giay, Hanoi, Vietnam',
      legalRepresentative: 'Duc Dang',
      hotline: '0901234567',
      supportEmail: 'support@example.com',
      moitVerificationUrl: Uri.parse(
        'https://online.gov.vn/Home/WebDetails/123456',
      ),
      copyrightHolder: '© 2027 DucDang Platform Sandbox',
    );

    final navigationObserver = PlatformNavigationObserver(
      monitoring: monitoring,
      logger: logger,
    );

    final services = ShowcaseServices._(
      themeCubit: ThemeCubit(),
      localeCubit: LocaleCubit(),
      logSink: logSink,
      monitoringSink: monitoringSink,
      crashlyticsSink: crashlyticsSink,
      logger: logger,
      monitoring: monitoring,
      navigationObserver: navigationObserver,
      startupTracker: startupTracker,
      vault: vault,
      deferredDeepLinkStore: deferredDeepLinkStore,
      sessionLifecycle: sessionLifecycle,
      redirectPolicy: redirectPolicy,
      secureUrlHelper: secureUrlHelper,
      clipboardService: clipboardService,
      mediaExportService: mediaExportService,
      screenProtectionService: screenProtectionService,
      authRepository: authRepository,
      localAuthAdapter: localAuthAdapter,
      authCubit: authCubit,
      mfaCubit: mfaCubit,
      paymentRepository: paymentRepository,
      iapAdapter: iapAdapter,
      gatewayRegistry: gatewayRegistry,
      checkoutCubit: checkoutCubit,
      orderTrackingCubit: orderTrackingCubit,
      iapCubit: iapCubit,
      notificationRepository: notificationRepository,
      notificationLiveChannel: notificationLiveChannel,
      unreadCountCubit: unreadCountCubit,
      notificationCenterCubit: notificationCenterCubit,
      notificationPreferencesCubit: notificationPreferencesCubit,
      connectedDevicesCubit: connectedDevicesCubit,
      policyProvider: policyProvider,
      policyDocumentCubit: policyDocumentCubit,
      sampleEntity: sampleEntity,
    );

    // Pre-hydrate deterministic sandbox data so every page opens populated.
    unawaited(services.hydrateInitialData());
    return services;
  }

  new _({
    required this.themeCubit,
    required this.localeCubit,
    required this.logSink,
    required this.monitoringSink,
    required this.crashlyticsSink,
    required this.logger,
    required this.monitoring,
    required this.navigationObserver,
    required this.startupTracker,
    required this.vault,
    required this.deferredDeepLinkStore,
    required this.sessionLifecycle,
    required this.redirectPolicy,
    required this.secureUrlHelper,
    required this.clipboardService,
    required this.mediaExportService,
    required this.screenProtectionService,
    required this.authRepository,
    required this.localAuthAdapter,
    required this.authCubit,
    required this.mfaCubit,
    required this.paymentRepository,
    required this.iapAdapter,
    required this.gatewayRegistry,
    required this.checkoutCubit,
    required this.orderTrackingCubit,
    required this.iapCubit,
    required this.notificationRepository,
    required this.notificationLiveChannel,
    required this.unreadCountCubit,
    required this.notificationCenterCubit,
    required this.notificationPreferencesCubit,
    required this.connectedDevicesCubit,
    required this.policyProvider,
    required this.policyDocumentCubit,
    required this.sampleEntity,
  });

  /// Theme cubit controlling light/dark/system mode and seed color.
  final ThemeCubit themeCubit;

  /// Locale cubit toggling EN ↔ VI.
  final LocaleCubit localeCubit;

  /// Bounded in-memory log sink.
  final RingBufferLogSink logSink;

  /// Bounded in-memory monitoring sink.
  final RingBufferMonitoringSink monitoringSink;

  /// Web-safe Firebase Crashlytics monitoring sink.
  final FirebaseCrashlyticsMonitoringSink crashlyticsSink;

  /// Structured PII-sanitizing logger.
  final PlatformLogger logger;

  /// Unified monitoring facade.
  final MonitoringFacade monitoring;

  /// Navigation observer pushing breadcrumbs into [monitoring] and [logger].
  final PlatformNavigationObserver navigationObserver;

  /// Startup milestone tracker.
  final StartupPerformanceTracker startupTracker;

  /// In-memory secure storage vault.
  final InMemorySecureStorageVault vault;

  /// In-memory deferred deep-link store.
  final InMemoryDeferredDeepLinkStore deferredDeepLinkStore;

  /// Session teardown/sync notifier.
  final SessionLifecycleNotifier sessionLifecycle;

  /// Redirect URL safety policy.
  final RedirectSafetyPolicy redirectPolicy;

  /// External URL validator & launcher helper.
  final SecureUrlHelper secureUrlHelper;

  /// Security-screened clipboard service.
  final DefaultPlatformClipboardService clipboardService;

  /// Media export service.
  final DefaultMediaExportService mediaExportService;

  /// Web-safe screen protection service.
  final MethodChannelScreenProtectionService screenProtectionService;

  /// Sandbox in-memory auth repository.
  final SandboxAuthRepository authRepository;

  /// Sandbox local biometric/PIN adapter.
  final SandboxLocalAuthAdapter localAuthAdapter;

  /// Auth state cubit.
  final AuthCubit authCubit;

  /// MFA management/enrollment/challenge cubit.
  final MfaCubit mfaCubit;

  /// Sandbox payment repository.
  final SandboxPaymentRepository paymentRepository;

  /// Sandbox IAP adapter + verification port.
  final SandboxIapStoreAdapter iapAdapter;

  /// Web payment gateway adapter registry.
  final PaymentGatewayRegistry gatewayRegistry;

  /// Checkout flow cubit.
  final CheckoutCubit checkoutCubit;

  /// Order tracking cubit.
  final OrderTrackingCubit orderTrackingCubit;

  /// In-app purchase cubit.
  final IapCubit iapCubit;

  /// Sandbox notification repository.
  final SandboxNotificationRepository notificationRepository;

  /// Sandbox notification live event channel.
  final SandboxNotificationLiveChannel notificationLiveChannel;

  /// Live unread count cubit.
  final UnreadCountCubit unreadCountCubit;

  /// Paginated notification inbox cubit.
  final NotificationCenterCubit notificationCenterCubit;

  /// Notification preferences cubit.
  final NotificationPreferencesCubit notificationPreferencesCubit;

  /// Connected push devices cubit.
  final ConnectedDevicesCubit connectedDevicesCubit;

  /// Bundled policy document provider for Compliance VN.
  final BundledPolicyDocumentProvider policyProvider;

  /// Policy document cubit.
  final PolicyDocumentCubit policyDocumentCubit;

  /// Sample legal entity metadata for MoIT compliance views.
  final LegalEntityProfile sampleEntity;

  /// Hydrates initial sandbox records for immediate interactive previews.
  Future<void> hydrateInitialData() async {
    logger.info('Showcase sandbox hydrated');
    await monitoring.recordEvent(
      'showcase_hydrated',
      attributes: const <String, Object?>{'mode': 'sandbox'},
    );
    await mfaCubit.loadFactors();
    await checkoutCubit.prepareQuote(
      itemId: 'plan-starter',
      quantity: 1,
      providerId: 'SePay',
      currencyCode: 'VND',
    );
    await iapCubit.loadProducts(const <String>{'pro_monthly'});
    await unreadCountCubit.start();
    await notificationCenterCubit.loadInitial();
    await notificationPreferencesCubit.load();
    await connectedDevicesCubit.load();
    await policyDocumentCubit.load(
      DisclosureType.generalTerms,
      localeCode: 'en',
    );
    startupTracker.mark('hydrated');
  }

  /// Releases cubits and stream controllers cleanly.
  Future<void> dispose() async {
    await themeCubit.close();
    await localeCubit.close();
    await authCubit.close();
    await mfaCubit.close();
    await checkoutCubit.close();
    await orderTrackingCubit.close();
    await iapCubit.close();
    await unreadCountCubit.close();
    await notificationCenterCubit.close();
    await notificationPreferencesCubit.close();
    await connectedDevicesCubit.close();
    await policyDocumentCubit.close();
    await authRepository.dispose();
    await paymentRepository.dispose();
    await iapAdapter.dispose();
    await notificationLiveChannel.dispose();
    await sessionLifecycle.dispose();
  }
}
