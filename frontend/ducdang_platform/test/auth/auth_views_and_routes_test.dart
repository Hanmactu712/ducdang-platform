import 'package:ducdang_platform/auth.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:material_ui/material_ui.dart';

void main() {
  testWidgets(
    'LoginView, RegisterView, and EmailVerificationGateView interact cleanly',
    (tester) async {
      String? email;
      String? password;
      AuthProviderType? provider;
      var guest = false;

      await tester.pumpWidget(
        MaterialApp(
          home: Scaffold(
            body: SingleChildScrollView(
              child: LoginView(
                onSignInWithEmail: (e, p) async {
                  email = e;
                  password = p;
                },
                onSignInWithProvider: (p) => provider = p,
                onContinueAsGuest: () => guest = true,
                onOpenForgotPassword: () {},
                onOpenRegister: () {},
                errorMessage: 'Bad login',
              ),
            ),
          ),
        ),
      );
      expect(find.text('Bad login'), findsOneWidget);
      await tester.enterText(find.byType(TextField).first, 'user@example.com');
      await tester.enterText(find.byType(TextField).last, 'secret123');
      await tester.tap(find.text('Sign in').last);
      await tester.pump();
      expect(email, 'user@example.com');
      expect(password, 'secret123');

      await tester.tap(find.text('Continue with Google'));
      expect(provider, AuthProviderType.google);
      await tester.tap(find.text('Continue as guest'));
      expect(guest, isTrue);
      await tester.tap(find.text('Forgot password?'));
      await tester.tap(find.text('Create an account'));

      await tester.pumpWidget(
        MaterialApp(
          home: Scaffold(
            body: AuthProviderButtonStack(
              providers: const {
                AuthProviderType.facebook,
                AuthProviderType.apple,
              },
              onProviderSelected: (p) => provider = p,
            ),
          ),
        ),
      );
      await tester.tap(find.text('Continue with Facebook'));
      expect(provider, AuthProviderType.facebook);
      await tester.tap(find.text('Continue with Apple'));
      expect(provider, AuthProviderType.apple);

      await tester.pumpWidget(
        MaterialApp(
          home: Scaffold(
            body: AuthProviderButtonStack(
              providers: const {},
              onProviderSelected: (_) {},
            ),
          ),
        ),
      );
      await tester.pumpWidget(
        MaterialApp(
          home: Scaffold(
            body: MfaManagementView(
              enrolledFactors: const [],
              onEnrollTotp: () {},
              onUnenrollFactor: (_) {},
            ),
          ),
        ),
      );
      expect(find.text('No factors enrolled'), findsOneWidget);

      await tester.pumpWidget(
        MaterialApp(
          home: Scaffold(
            body: SingleChildScrollView(
              child: RegisterView(
                onRegister: (e, p) async {},
                onBackToLogin: () {},
                errorMessage: 'Weak password',
              ),
            ),
          ),
        ),
      );
      expect(find.text('Weak password'), findsOneWidget);
      await tester.enterText(find.byType(TextField).first, 'new@example.com');
      await tester.enterText(find.byType(TextField).last, 'pass1234');
      await tester.tap(find.text('Create account').last);
      expect(find.text('Back to sign in'), findsOneWidget);

      var refreshed = false;
      var resent = false;
      await tester.pumpWidget(
        MaterialApp(
          home: Scaffold(
            body: EmailVerificationGateView(
              maskedEmail: 'u***@example.com',
              onResendVerification: () => resent = true,
              onRefreshStatus: () => refreshed = true,
              onSignOut: () {},
            ),
          ),
        ),
      );
      await tester.tap(find.text('I have verified'));
      await tester.tap(find.text('Resend link'));
      expect(refreshed, isTrue);
      expect(resent, isTrue);
    },
  );

  testWidgets(
    'MfaEnrollmentView, MfaManagementView, dialogs, banner, and AuthRouteModule work',
    (tester) async {
      String? confirmed;
      String? copiedSecret;
      const setup = TotpEnrollmentSetup(
        secretKey: 'JBSWY3DPEHPK3PXP',
        otpAuthUri: 'otpauth://totp/Acme:u?secret=JBSWY3DPEHPK3PXP',
        sessionHandle: 'handle',
      );
      await tester.pumpWidget(
        MaterialApp(
          home: Scaffold(
            body: SingleChildScrollView(
              child: MfaEnrollmentView(
                setup: setup,
                onConfirmCode: (c) async => confirmed = c,
                onCopySecret: (s) async => copiedSecret = s,
                errorMessage: 'Invalid code',
              ),
            ),
          ),
        ),
      );
      expect(find.text('Invalid code'), findsOneWidget);
      await tester.enterText(find.byType(TextField), '123456');
      await tester.tap(find.text('Enable two-factor auth'));
      expect(confirmed, '123456');
      expect(copiedSecret, isNull);

      String? removed;
      await tester.pumpWidget(
        MaterialApp(
          home: Scaffold(
            body: MfaManagementView(
              enrolledFactors: const [
                MfaFactorInfo(
                  uid: 'totp-1',
                  factorType: MfaFactorType.totp,
                  displayName: 'My Authenticator',
                ),
              ],
              onEnrollTotp: () {},
              onUnenrollFactor: (id) => removed = id,
              supportResetUrl: Uri.parse('https://support.example.com/reset'),
            ),
          ),
        ),
      );
      expect(find.text('My Authenticator'), findsOneWidget);
      await tester.tap(find.text('Remove'));
      expect(removed, 'totp-1');

      await tester.pumpWidget(
        MaterialApp(
          home: Scaffold(
            body: Column(
              children: [
                const SessionVerificationBanner(),
                Builder(
                  builder: (context) => TextButton(
                    onPressed: () => showDialog<void>(
                      context: context,
                      builder: (_) => ReauthDialog(onReauthenticate: () {}),
                    ),
                    child: const Text('Open Reauth'),
                  ),
                ),
                Builder(
                  builder: (context) => TextButton(
                    onPressed: () => showDialog<void>(
                      context: context,
                      builder: (_) =>
                          SessionExpiredDialog(onSignInAgain: () {}),
                    ),
                    child: const Text('Open Expired'),
                  ),
                ),
              ],
            ),
          ),
        ),
      );
      expect(find.text('Verifying your session…'), findsOneWidget);
      await tester.tap(find.text('Open Reauth'));
      await tester.pump();
      await tester.pump(const Duration(milliseconds: 300));
      await tester.tap(find.text('Cancel'));
      await tester.pump();
      await tester.pump(const Duration(milliseconds: 300));
      await tester.tap(find.text('Open Reauth'));
      await tester.pump();
      await tester.pump(const Duration(milliseconds: 300));
      await tester.tap(find.text('Re-authenticate'));
      await tester.pump();
      await tester.pump(const Duration(milliseconds: 300));

      await tester.tap(find.text('Open Expired'));
      await tester.pump();
      await tester.pump(const Duration(milliseconds: 300));
      await tester.tap(find.text('Sign in'));
      await tester.pump();
      await tester.pump(const Duration(milliseconds: 300));

      final module = AuthRouteModule(
        loginBuilder: (_) => const SizedBox.shrink(),
        registerBuilder: (_) => const SizedBox.shrink(),
        passwordResetBuilder: (_) => const SizedBox.shrink(),
        verifyEmailBuilder: (_) => const SizedBox.shrink(),
        mfaChallengeBuilder: (_) => const SizedBox.shrink(),
        mfaEnrollBuilder: (_) => const SizedBox.shrink(),
        mfaManageBuilder: (_) => const SizedBox.shrink(),
      );
      expect(module.routes.length, 7);
      final ctx = tester.element(find.byType(Scaffold));
      for (final route in module.routes) {
        expect(route.name, isNotEmpty);
        expect(
          route.toGoRoute(notFoundBuilder: (_, _) => const SizedBox.shrink()),
          isNotNull,
        );
      }
      expect(ctx.mounted, isTrue);
      await tester.pumpWidget(
        MaterialApp(
          home: Scaffold(
            body: MfaChallengeView(
              enrolledFactors: const [
                MfaFactorInfo(
                  uid: 's1',
                  factorType: MfaFactorType.sms,
                  displayName: 'Phone',
                ),
              ],
              onVerifyCode: (_, _) async {},
              onStartSmsChallenge: (_) async {},
              supportResetUrl: Uri.parse('https://support.example.com'),
              errorMessage: 'CSP blocked',
            ),
          ),
        ),
      );
      expect(find.text('CSP blocked'), findsOneWidget);
      await tester.tap(find.text('Send SMS code'));
      await tester.enterText(find.byType(TextField), '654321');
      await tester.tap(find.text('Verify'));
    },
  );
}
