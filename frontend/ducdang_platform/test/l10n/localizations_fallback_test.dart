import 'package:cupertino_ui/cupertino_ui.dart'
    show GlobalCupertinoLocalizations;
import 'package:ducdang_platform/ducdang_platform.dart';
import 'package:flutter_localizations/flutter_localizations.dart'
    show GlobalWidgetsLocalizations;
import 'package:flutter_test/flutter_test.dart';
import 'package:material_ui/material_ui.dart';

void main() {
  testWidgets(
    'resolves English fallback without throwing when delegate is omitted',
    (tester) async {
      late DucDangPlatformLocalizations l10n;
      await tester.pumpWidget(
        MaterialApp(
          home: Builder(
            builder: (context) {
              l10n = resolveDucDangPlatformLocalizations(context);
              return Column(
                children: [
                  Text(l10n.authSignInTitle),
                  Text(l10n.complianceLegalHubTitle),
                  Text(l10n.designRetryAction),
                  Text(l10n.notificationsNotificationsTitle),
                  Text(l10n.paymentsCheckoutTitle),
                  Text(l10n.securityUnlockTitle),
                ],
              );
            },
          ),
        ),
      );

      expect(l10n, isA<DucDangPlatformLocalizationsEn>());
      expect(find.text('Sign In'), findsOneWidget);
      expect(find.text('Legal & Information'), findsOneWidget);
      expect(find.text('Retry'), findsOneWidget);
      expect(find.text('Notifications'), findsOneWidget);
      expect(find.text('Checkout'), findsOneWidget);
      expect(find.text('Unlock to continue'), findsOneWidget);
    },
  );

  testWidgets('resolves English fallback for unsupported locale fr', (
    tester,
  ) async {
    late DucDangPlatformLocalizations l10n;
    await tester.pumpWidget(
      MaterialApp(
        locale: const Locale('fr'),
        localizationsDelegates: const [
          GlobalMaterialLocalizations.delegate,
          GlobalWidgetsLocalizations.delegate,
          GlobalCupertinoLocalizations.delegate,
        ],
        supportedLocales: const [Locale('en'), Locale('fr')],
        home: Builder(
          builder: (context) {
            l10n = resolveDucDangPlatformLocalizations(context);
            return Text(l10n.authSignInTitle);
          },
        ),
      ),
    );

    expect(l10n, isA<DucDangPlatformLocalizationsEn>());
    expect(find.text('Sign In'), findsOneWidget);
  });

  testWidgets(
    'resolves Vietnamese strings when DucDangPlatformLocalizations.delegate and Locale(vi) are registered',
    (tester) async {
      late DucDangPlatformLocalizations l10n;
      await tester.pumpWidget(
        MaterialApp(
          locale: const Locale('vi'),
          localizationsDelegates: const [
            DucDangPlatformLocalizations.delegate,
            GlobalMaterialLocalizations.delegate,
            GlobalWidgetsLocalizations.delegate,
            GlobalCupertinoLocalizations.delegate,
          ],
          supportedLocales: DucDangPlatformLocalizations.supportedLocales,
          home: Builder(
            builder: (context) {
              l10n = resolveDucDangPlatformLocalizations(context);
              return Column(
                children: [
                  Text(l10n.authSignInTitle),
                  Text(l10n.complianceLegalHubTitle),
                  Text(l10n.designRetryAction),
                  Text(l10n.notificationsNotificationsTitle),
                  Text(l10n.paymentsCheckoutTitle),
                  Text(l10n.securityUnlockTitle),
                ],
              );
            },
          ),
        ),
      );

      expect(l10n, isA<DucDangPlatformLocalizationsVi>());
      expect(find.text('Đăng nhập'), findsOneWidget);
      expect(find.text('Pháp lý & Thông tin'), findsOneWidget);
      expect(find.text('Thử lại'), findsOneWidget);
      expect(find.text('Thông báo'), findsOneWidget);
      expect(find.text('Thanh toán'), findsOneWidget);
      expect(find.text('Mở khóa để tiếp tục'), findsOneWidget);
    },
  );
}
