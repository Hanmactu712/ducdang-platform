import 'package:cupertino_ui/cupertino_ui.dart'
    show GlobalCupertinoLocalizations;
import 'package:ducdang_platform/compliance_vn.dart';
import 'package:ducdang_platform/core.dart';
import 'package:ducdang_platform/design_system.dart';
import 'package:ducdang_platform/l10n.dart';
import 'package:ducdang_platform/notifications.dart';
import 'package:ducdang_platform/payments.dart';
import 'package:flutter_bloc/flutter_bloc.dart';
import 'package:flutter_localizations/flutter_localizations.dart'
    show GlobalWidgetsLocalizations;
import 'package:material_ui/material_ui.dart';

import 'sample_router.dart';

/// Root widget for the standalone sandboxed multi-platform reference app.
///
class SampleApp extends StatefulWidget {
  /// Creates a [SampleApp].
  const SampleApp({super.key});

  @override
  State<SampleApp> createState() => _SampleAppState();
}

class _SampleAppState extends State<SampleApp> {
  static const BrandThemeConfig _brand = BrandThemeConfig(
    brandName: 'Platform Sample',
    primaryColor: Color(0xFF0F766E),
  );

  static const LegalEntityProfile _entity = LegalEntityProfile(
    legalName: 'Sample Technology LLC',
    enterpriseCode: '0123456789',
    issuedDate: '2026-01-01',
    issuingAuthority: 'DPI Sample City',
    registeredAddress: '100 Example Ave, District 1',
    hotline: '+842800000000',
    supportEmail: 'support@example.invalid',
    copyrightHolder: 'Sample Technology LLC',
  );

  late final ThemeCubit _themeCubit;
  late final LocaleCubit _localeCubit;
  late final SandboxPaymentRepository _paymentRepo;
  late final PaymentGatewayRegistry _gatewayRegistry;
  late final SandboxIapStoreAdapter _iapAdapter;
  late final SandboxNotificationRepository _notifRepo;
  late final SandboxNotificationLiveChannel _notifChannel;
  late final DeferredDeepLinkStore _deepLinkStore;
  late final ManagedGoRouter _managedRouter;

  @override
  void initState() {
    super.initState();
    _themeCubit = ThemeCubit();
    _localeCubit = LocaleCubit();
    _paymentRepo = SandboxPaymentRepository();
    _gatewayRegistry = PaymentGatewayRegistry()
      ..register(const VnPayGatewayAdapter())
      ..register(const SePayGatewayAdapter())
      ..register(const StripeGatewayAdapter());
    _iapAdapter = SandboxIapStoreAdapter();
    _notifRepo = SandboxNotificationRepository();
    _notifChannel = SandboxNotificationLiveChannel();
    _deepLinkStore = InMemoryDeferredDeepLinkStore();
    _managedRouter = createSampleRouter(
      moitMode: MoitComplianceMode.pendingReview,
      legalEntity: _entity,
      paymentRepo: _paymentRepo,
      gatewayRegistry: _gatewayRegistry,
      iapAdapter: _iapAdapter,
      notifRepo: _notifRepo,
      notifChannel: _notifChannel,
      deepLinkStore: _deepLinkStore,
    );
  }

  @override
  void dispose() {
    _managedRouter.dispose();
    _themeCubit.close();
    _localeCubit.close();
    _paymentRepo.dispose();
    _iapAdapter.dispose();
    _notifChannel.dispose();
    super.dispose();
  }

  @override
  Widget build(BuildContext context) {
    return MultiBlocProvider(
      providers: [
        BlocProvider<ThemeCubit>.value(value: _themeCubit),
        BlocProvider<LocaleCubit>.value(value: _localeCubit),
      ],
      child: BlocBuilder<ThemeCubit, ThemeState>(
        builder: (context, themeState) => BlocBuilder<LocaleCubit, LocaleState>(
          builder: (context, localeState) => MaterialApp.router(
            title: _brand.brandName,
            debugShowCheckedModeBanner: false,
            theme: ThemeFactory.buildLight(brand: _brand),
            darkTheme: ThemeFactory.buildDark(brand: _brand),
            themeMode: themeState.themeMode,
            locale: localeState.locale,
            supportedLocales: _brand.supportedLocales,
            localizationsDelegates: const [
              DucDangPlatformLocalizations.delegate,
              GlobalMaterialLocalizations.delegate,
              GlobalWidgetsLocalizations.delegate,
              GlobalCupertinoLocalizations.delegate,
            ],
            routerConfig: _managedRouter.router,
          ),
        ),
      ),
    );
  }
}
