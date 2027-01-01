import 'package:ducdang_platform/auth.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:material_ui/material_ui.dart';

void main() {
  testWidgets(
    'MfaChallengeView renders MfaFactorPicker when >1 factor enrolled',
    (tester) async {
      String? verifiedUid;
      String? verifiedCode;
      await tester.pumpWidget(
        MaterialApp(
          home: Scaffold(
            body: MfaChallengeView(
              enrolledFactors: const [
                MfaFactorInfo(
                  uid: 'totp-1',
                  factorType: MfaFactorType.totp,
                  displayName: 'Authenticator App',
                ),
                MfaFactorInfo(
                  uid: 'sms-1',
                  factorType: MfaFactorType.sms,
                  displayName: 'Phone SMS',
                ),
              ],
              onVerifyCode: (uid, code) async {
                verifiedUid = uid;
                verifiedCode = code;
              },
            ),
          ),
        ),
      );

      expect(find.byType(MfaFactorPicker), findsOneWidget);
      await tester.tap(find.text('Phone SMS'));
      await tester.pump();
      await tester.enterText(find.byType(TextField), '123456');
      await tester.tap(find.text('Verify'));
      await tester.pump();

      expect(verifiedUid, 'sms-1');
      expect(verifiedCode, '123456');
    },
  );

  testWidgets(
    'PasswordResetView, AccountLinkingSheet, and PendingDeletionBanner render',
    (tester) async {
      await tester.pumpWidget(
        MaterialApp(
          home: Scaffold(
            body: SingleChildScrollView(
              child: Column(
                children: [
                  PasswordResetView(onSubmitEmail: (_) async {}),
                  AccountLinkingSheet(
                    providers: const [AuthProviderType.google],
                    onLinkProvider: (_) {},
                  ),
                  const PendingDeletionBanner(message: 'Scheduled in 30 days'),
                ],
              ),
            ),
          ),
        ),
      );
      expect(find.text('Reset password'), findsOneWidget);
      expect(find.text('Link a permanent account'), findsOneWidget);
      expect(find.text('Scheduled in 30 days'), findsOneWidget);
    },
  );
}
