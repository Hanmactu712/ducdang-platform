import 'dart:async';

import 'package:cupertino_ui/cupertino_ui.dart'
    show GlobalCupertinoLocalizations;
import 'package:ducdang_platform/ducdang_platform.dart';
import 'package:flutter_bloc/flutter_bloc.dart';
import 'package:flutter_localizations/flutter_localizations.dart'
    show GlobalWidgetsLocalizations;
import 'package:material_ui/material_ui.dart';

import 'src/app/showcase_router.dart';
import 'src/showcase_services.dart';

void main() {
  final services = ShowcaseServices.create();
  Bloc.observer = PlatformBlocObserver(logger: services.logger);

  runApp(DucDangPlatformExampleApp(services: services));
}

/// Interactive showcase app demonstrating all 9 public barrels of
/// `ducdang_platform` offline using deterministic sandbox adapters.
class DucDangPlatformExampleApp extends StatefulWidget {
  /// Creates a [DucDangPlatformExampleApp].
  const new({this.services, super.key});

  /// Optional pre-built service container (useful for widget tests).
  final ShowcaseServices? services;

  @override
  State<DucDangPlatformExampleApp> createState() =>
      _DucDangPlatformExampleAppState();
}

class _DucDangPlatformExampleAppState extends State<DucDangPlatformExampleApp> {
  late final ShowcaseServices _services;
  late final bool _ownsServices;
  late final ManagedGoRouter _managedRouter;

  @override
  void initState() {
    super.initState();
    _ownsServices = widget.services == null;
    _services = widget.services ?? ShowcaseServices.create();
    _managedRouter = buildShowcaseRouter(_services);
  }

  @override
  void dispose() {
    _managedRouter.dispose();
    if (_ownsServices) {
      unawaited(_services.dispose());
    }
    super.dispose();
  }

  @override
  Widget build(BuildContext context) {
    return MultiBlocProvider(
      providers: [
        BlocProvider<ThemeCubit>.value(value: _services.themeCubit),
        BlocProvider<LocaleCubit>.value(value: _services.localeCubit),
        BlocProvider<AuthCubit>.value(value: _services.authCubit),
        BlocProvider<MfaCubit>.value(value: _services.mfaCubit),
        BlocProvider<CheckoutCubit>.value(value: _services.checkoutCubit),
        BlocProvider<OrderTrackingCubit>.value(
          value: _services.orderTrackingCubit,
        ),
        BlocProvider<IapCubit>.value(value: _services.iapCubit),
        BlocProvider<UnreadCountCubit>.value(value: _services.unreadCountCubit),
        BlocProvider<NotificationCenterCubit>.value(
          value: _services.notificationCenterCubit,
        ),
        BlocProvider<NotificationPreferencesCubit>.value(
          value: _services.notificationPreferencesCubit,
        ),
        BlocProvider<ConnectedDevicesCubit>.value(
          value: _services.connectedDevicesCubit,
        ),
        BlocProvider<PolicyDocumentCubit>.value(
          value: _services.policyDocumentCubit,
        ),
      ],
      child: BlocBuilder<ThemeCubit, ThemeState>(
        builder: (context, themeState) {
          final brand = BrandThemeConfig(
            brandName: 'ducdang_platform Showcase',
            primaryColor: themeState.seedColor ?? PlatformColors.primary,
          );
          return BlocBuilder<LocaleCubit, LocaleState>(
            builder: (context, localeState) {
              return MaterialApp.router(
                title: 'ducdang_platform Showcase',
                theme: ThemeFactory.buildLight(brand: brand),
                darkTheme: ThemeFactory.buildDark(brand: brand),
                themeMode: themeState.themeMode,
                locale: localeState.locale,
                localizationsDelegates: const [
                  DucDangPlatformLocalizations.delegate,
                  GlobalMaterialLocalizations.delegate,
                  GlobalWidgetsLocalizations.delegate,
                  GlobalCupertinoLocalizations.delegate,
                ],
                supportedLocales: DucDangPlatformLocalizations.supportedLocales,
                routerConfig: _managedRouter.router,
              );
            },
          );
        },
      ),
    );
  }
}
