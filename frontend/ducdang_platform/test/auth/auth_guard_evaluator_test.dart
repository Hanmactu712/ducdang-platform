import 'package:ducdang_platform/auth.dart';
import 'package:flutter_test/flutter_test.dart';

void main() {
  const routes = AuthGuardRoutes(
    login: '/login',
    emailVerification: '/verify-email',
    mfaEnrollment: '/mfa/enroll',
    mfaChallenge: '/mfa/challenge',
    permanentAccountRequired: '/account-required',
  );

  const mandatoryEvaluator = AuthGuardEvaluator(
    mfaPolicy: MfaPolicy.mandatory,
    routes: routes,
    enablePendingDeletionGuard: true,
  );

  AuthAccount buildAccount({
    bool isAnonymous = false,
    bool emailVerified = false,
    List<AuthProviderType> providers = const [AuthProviderType.emailPassword],
    List<MfaFactorInfo> factors = const [],
    AccountDeletionStatus deletionStatus = AccountDeletionStatus.active,
  }) =>
      AuthAccount(
        uid: 'u1',
        isAnonymous: isAnonymous,
        emailVerified: emailVerified,
        maskedIdentifier: 'a***@example.com',
        providers: providers,
        enrolledFactors: factors,
        deletionStatus: deletionStatus,
      );

  group('AuthGuardEvaluator deterministic priority order', () {
    test('Priority 1: /legal/* bypasses auth, 2FA, and pending-deletion', () {
      expect(
        mandatoryEvaluator.evaluate(
          currentPath: '/legal/terms',
          currentUri: '/legal/terms',
          isAuthenticated: false,
          isVerifyingSession: false,
          hasPendingMfaChallenge: true,
        ),
        const AllowAccess(),
      );
    });

    test(
        'Priority 2: pending MFA challenge routes to challenge (null if already there)',
        () {
      expect(
        mandatoryEvaluator.evaluate(
          currentPath: '/home',
          currentUri: '/home',
          isAuthenticated: false,
          isVerifyingSession: false,
          hasPendingMfaChallenge: true,
        ),
        const RedirectToMfaChallenge(),
      );
      expect(
        mandatoryEvaluator.evaluate(
          currentPath: '/mfa/challenge',
          currentUri: '/mfa/challenge',
          isAuthenticated: false,
          isVerifyingSession: false,
          hasPendingMfaChallenge: true,
        ),
        isNull,
      );
    });

    test(
        'Priority 3-7: unauthenticated, anonymous, unverified, no-MFA, pending-deletion',
        () {
      expect(
        mandatoryEvaluator.evaluate(
          currentPath: '/home',
          currentUri: '/home?tab=1',
          isAuthenticated: false,
          isVerifyingSession: false,
          hasPendingMfaChallenge: false,
        ),
        const RedirectToLogin('/home?tab=1'),
      );

      expect(
        mandatoryEvaluator.evaluate(
          currentPath: '/home',
          currentUri: '/home',
          isAuthenticated: true,
          isVerifyingSession: false,
          hasPendingMfaChallenge: false,
          account: buildAccount(isAnonymous: true),
        ),
        const RedirectToPermanentAccountRequired(),
      );

      expect(
        mandatoryEvaluator.evaluate(
          currentPath: '/home',
          currentUri: '/home',
          isAuthenticated: true,
          isVerifyingSession: false,
          hasPendingMfaChallenge: false,
          account: buildAccount(),
        ),
        const RedirectToEmailVerification(),
      );

      expect(
        mandatoryEvaluator.evaluate(
          currentPath: '/home',
          currentUri: '/home',
          isAuthenticated: true,
          isVerifyingSession: false,
          hasPendingMfaChallenge: false,
          account: buildAccount(providers: const [AuthProviderType.google]),
        ),
        const RedirectToMfaEnrollment(),
      );

      expect(
        mandatoryEvaluator.evaluate(
          currentPath: '/home',
          currentUri: '/home',
          isAuthenticated: true,
          isVerifyingSession: false,
          hasPendingMfaChallenge: false,
          account: buildAccount(
            emailVerified: true,
            factors: const [
              MfaFactorInfo(
                uid: 'f1',
                factorType: MfaFactorType.totp,
                displayName: 'Authenticator',
              ),
            ],
            deletionStatus: AccountDeletionStatus.pendingDeletion,
          ),
        ),
        const RedirectToPendingDeletionGate(),
      );
    });
  });
}
