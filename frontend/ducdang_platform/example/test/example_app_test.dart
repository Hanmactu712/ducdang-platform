import 'package:ducdang_platform/ducdang_platform.dart';
import 'package:ducdang_platform_example/main.dart';
import 'package:ducdang_platform_example/src/showcase_services.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:material_ui/material_ui.dart';

void main() {
  testWidgets('navigates across all showcase sections without exceptions', (
    tester,
  ) async {
    tester.view.physicalSize = const Size(1440, 900);
    tester.view.devicePixelRatio = 1;
    addTearDown(tester.view.resetPhysicalSize);
    addTearDown(tester.view.resetDevicePixelRatio);

    final services = ShowcaseServices.create();
    addTearDown(services.dispose);

    await tester.pumpWidget(DucDangPlatformExampleApp(services: services));
    await tester.pumpAndSettle();

    expect(find.text('Live Platform Status'), findsOneWidget);
    expect(find.text('Design System'), findsOneWidget);

    // Navigate via AdaptiveScaffold persistent drawer.
    await tester.tap(find.text('Design'));
    await tester.pumpAndSettle();
    expect(find.text('Design Tokens & Brand Extension'), findsOneWidget);

    await tester.tap(find.text('Core'));
    await tester.pumpAndSettle();
    expect(
      find.text(
        'EnvironmentConfig, ServiceEndpointsConfig & StoreCompliancePolicy',
      ),
      findsOneWidget,
    );

    await tester.tap(find.text('Security'));
    await tester.pumpAndSettle();
    expect(find.text('SecureUrlHelper'), findsOneWidget);

    await tester.tap(find.text('Observability'));
    await tester.pumpAndSettle();
    expect(
      find.text('FirebaseCrashlyticsMonitoringSink & MonitoringFacade'),
      findsOneWidget,
    );

    await tester.tap(find.text('Auth'));
    // SessionVerificationBanner animates an indeterminate progress indicator.
    await tester.pump();
    await tester.pump(const Duration(milliseconds: 300));
    expect(find.text('Sandbox Session State Simulator'), findsOneWidget);

    await tester.tap(find.text('Compliance VN'));
    await tester.pump();
    await tester.pump(const Duration(milliseconds: 300));
    expect(
      find.text('3-State MoitLegalFooter & MoitConfigValidator'),
      findsOneWidget,
    );

    await tester.tap(find.text('Commerce'));
    await tester.pump();
    await tester.pump(const Duration(milliseconds: 300));
    expect(find.text('Exact Integer Money & MoneyText'), findsOneWidget);

    await tester.tap(find.text('Notifications'));
    await tester.pump();
    await tester.pump(const Duration(milliseconds: 300));
    expect(
      find.text('Live Channel Controls & NotificationBell'),
      findsOneWidget,
    );

    expect(tester.takeException(), isNull);
  });

  testWidgets('toggles locale EN <-> VI and theme light <-> dark on compact', (
    tester,
  ) async {
    tester.view.physicalSize = const Size(390, 844);
    tester.view.devicePixelRatio = 1;
    addTearDown(tester.view.resetPhysicalSize);
    addTearDown(tester.view.resetDevicePixelRatio);

    final services = ShowcaseServices.create();
    addTearDown(services.dispose);

    await tester.pumpWidget(DucDangPlatformExampleApp(services: services));
    await tester.pumpAndSettle();

    expect(find.text('EN'), findsOneWidget);
    await tester.tap(find.text('EN'));
    await tester.pumpAndSettle();
    expect(services.localeCubit.state.language, SupportedLanguage.vietnamese);
    expect(find.text('VI'), findsOneWidget);

    await tester.tap(find.byIcon(Icons.dark_mode_outlined));
    await tester.pumpAndSettle();
    expect(services.themeCubit.state.themeMode, ThemeMode.dark);

    expect(tester.takeException(), isNull);
  });

  test(
    'SandboxAuthRepository supports sign-in, MFA enrollment, and sign-out',
    () async {
      final services = ShowcaseServices.create();
      addTearDown(services.dispose);

      await services.authCubit.signInWithEmail('user@example.com', 'secret123');
      expect(services.authCubit.state.status, AuthStatus.authenticated);

      final setupResult = await services.authRepository.startTotpEnrollment();
      expect(setupResult.isOk, isTrue);

      final badOtp = await services.authRepository.confirmTotpEnrollment(
        setupResult.valueOrNull!,
        '000000',
      );
      expect(badOtp.isError, isTrue);

      final goodOtp = await services.authRepository.confirmTotpEnrollment(
        setupResult.valueOrNull!,
        '123456',
      );
      expect(goodOtp.isOk, isTrue);

      await services.authCubit.signOut();
      expect(services.authCubit.state.status, AuthStatus.unauthenticated);
    },
  );
}
