import 'dart:async';

import 'package:ducdang_platform/auth.dart';
import 'package:ducdang_platform/core.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:mocktail/mocktail.dart';

class _MockAuthRepository extends Mock implements AuthRepository {}

class _MockAuthSyncHook extends Mock implements AuthSyncHook {}

void main() {
  setUpAll(() {
    registerFallbackValue(
      const AuthAccount(
        uid: 'fallback',
        isAnonymous: false,
        emailVerified: true,
        maskedIdentifier: 'f***@example.com',
      ),
    );
  });

  group('AuthCubit & MfaCubit', () {
    late _MockAuthRepository repo;
    late _MockAuthSyncHook hook;
    late StreamController<AuthAccount?> stream;

    const account = AuthAccount(
      uid: 'u1',
      isAnonymous: false,
      emailVerified: true,
      maskedIdentifier: 'u***@example.com',
      providers: [AuthProviderType.google],
    );

    setUp(() {
      repo = _MockAuthRepository();
      hook = _MockAuthSyncHook();
      stream = StreamController<AuthAccount?>.broadcast();
      when(() => repo.watchAuthStateChanges()).thenAnswer((_) => stream.stream);
    });

    tearDown(() async {
      await stream.close();
    });

    test(
      'runs AuthSyncHook.onSignedIn and restores DeferredDeepLinkStore route',
      () async {
        final deepLinks = InMemoryDeferredDeepLinkStore()
          ..setPendingRoute('/notifications');
        final lifecycle = SessionLifecycleNotifier();
        when(() => repo.signInWithProvider(AuthProviderType.apple))
            .thenAnswer((_) async => const Result.ok(account));
        when(() => hook.onSignedIn(account))
            .thenAnswer((_) async => const Result.ok(account));
        when(() => hook.onBeforeSignOut()).thenAnswer((_) async {});
        when(() => repo.signOut()).thenAnswer((_) async {});

        final cubit = AuthCubit(
          repository: repo,
          syncHook: hook,
          lifecycleNotifier: lifecycle,
          deferredDeepLinkStore: deepLinks,
        );

        await cubit.signInWithProvider(AuthProviderType.apple);
        expect(cubit.state.status, AuthStatus.authenticated);
        expect(cubit.state.restoredRoute, '/notifications');
        expect(deepLinks.pendingRoute, isNull);

        final teardowns = <String>[];
        final sub = lifecycle.onTeardown.listen(teardowns.add);
        await cubit.signOut();
        await Future<void>.delayed(Duration.zero);
        expect(teardowns, contains('sign_out'));
        verify(() => hook.onBeforeSignOut()).called(1);

        await sub.cancel();
        await cubit.close();
        await lifecycle.dispose();
      },
    );

    test('MfaCubit handles two-step SMS challenge and requiresRecentLogin on unenroll', () async {
      when(() => repo.startSmsMfaChallenge('sms-1'))
          .thenAnswer((_) async => const Result.ok('ver-99'));
      when(
        () => repo.resolveMfaChallenge(
          factorUid: 'sms-1',
          code: '654321',
          verificationId: 'ver-99',
        ),
      ).thenAnswer((_) async => const Result.ok(account));
      when(() => repo.unenrollFactor('sms-1')).thenAnswer(
        (_) async => const Result.error(
          AuthFailure(
            code: AuthFailureCode.requiresRecentLogin,
            message: 'Reauth required',
          ),
        ),
      );

      final cubit = MfaCubit(repository: repo);
      await cubit.startSmsChallenge('sms-1');
      expect(cubit.state.pendingVerificationId, 'ver-99');

      await cubit.resolveChallenge(factorUid: 'sms-1', code: '654321');
      expect(cubit.state.challengeResolvedAccount, account);
      expect(cubit.state.pendingVerificationId, isNull);

      await cubit.unenrollFactor('sms-1');
      expect(cubit.state.reauthRequired, isTrue);

      const totpFactor = MfaFactorInfo(
        uid: 'totp-1',
        factorType: MfaFactorType.totp,
        displayName: 'Authenticator',
      );
      const setup = TotpEnrollmentSetup(
        secretKey: 'BASE32',
        otpAuthUri: 'otpauth://totp/Acme:u?secret=BASE32',
        sessionHandle: 'sess',
      );
      when(() => repo.listEnrolledFactors())
          .thenAnswer((_) async => const Result.ok([totpFactor]));
      await cubit.loadFactors();
      expect(cubit.state.enrolledFactors, [totpFactor]);
      when(() => repo.listEnrolledFactors()).thenAnswer(
        (_) async => const Result.error(
          AuthFailure(code: AuthFailureCode.networkError, message: 'net'),
        ),
      );
      await cubit.loadFactors();

      when(() => repo.startTotpEnrollment())
          .thenAnswer((_) async => const Result.ok(setup));
      await cubit.startTotpEnrollment();
      expect(cubit.state.totpSetup, setup);
      when(() => repo.startTotpEnrollment()).thenAnswer(
        (_) async => const Result.error(
          AuthFailure(
            code: AuthFailureCode.requiresRecentLogin,
            message: 'reauth',
          ),
        ),
      );
      await cubit.startTotpEnrollment();
      expect(cubit.state.reauthRequired, isTrue);

      when(() => repo.confirmTotpEnrollment(setup, '123456'))
          .thenAnswer((_) async => const Result.ok(totpFactor));
      await cubit.startTotpEnrollment();
      // Reset to ok so confirm runs
      when(() => repo.startTotpEnrollment())
          .thenAnswer((_) async => const Result.ok(setup));
      await cubit.startTotpEnrollment();
      await cubit.confirmTotpEnrollment('123456');
      expect(cubit.state.totpSetup, isNull);
      when(() => repo.confirmTotpEnrollment(setup, '000000')).thenAnswer(
        (_) async => const Result.error(
          AuthFailure(code: AuthFailureCode.invalidOtpCode, message: 'bad'),
        ),
      );
      await cubit.startTotpEnrollment();
      await cubit.confirmTotpEnrollment('000000');

      when(() => repo.startSmsMfaChallenge('sms-bad')).thenAnswer(
        (_) async => const Result.error(
          AuthFailure(code: AuthFailureCode.rateLimited, message: 'limit'),
        ),
      );
      await cubit.startSmsChallenge('sms-bad');

      when(
        () => repo.resolveMfaChallenge(
          factorUid: 'sms-1',
          code: '000000',
        ),
      ).thenAnswer(
        (_) async => const Result.error(
          AuthFailure(code: AuthFailureCode.invalidOtpCode, message: 'bad'),
        ),
      );
      await cubit.resolveChallenge(factorUid: 'sms-1', code: '000000');

      when(() => repo.unenrollFactor('totp-1'))
          .thenAnswer((_) async => const Result.ok(null));
      await cubit.unenrollFactor('totp-1');
      expect(cubit.state.props.length, 7);
      expect(
        cubit.state.copyWith().pendingVerificationId,
        isNull,
      );
      expect(
        const MfaState(pendingVerificationId: 'v')
            .copyWith()
            .pendingVerificationId,
        'v',
      );

      await cubit.close();
    });

    test('AuthCubit covers email, anon, link, sync failure, mfa challenge, reset, and stream teardown', () async {
      when(() => repo.signInWithEmail('a@b.com', 'pw'))
          .thenAnswer((_) async => const Result.ok(account));
      when(() => repo.signUpWithEmail('a@b.com', 'pw'))
          .thenAnswer((_) async => const Result.ok(account));
      when(() => repo.signInAnonymously())
          .thenAnswer((_) async => const Result.ok(account));
      when(() => repo.linkWithProvider(AuthProviderType.google))
          .thenAnswer((_) async => const Result.ok(account));
      when(() => repo.sendPasswordResetEmail('a@b.com'))
          .thenAnswer((_) async => const Result.ok(null));
      when(() => repo.sendEmailVerification())
          .thenAnswer((_) async => const Result.ok(null));

      final lifecycle = SessionLifecycleNotifier();
      final cubit = AuthCubit(
        repository: repo,
        lifecycleNotifier: lifecycle,
      );
      await cubit.signInWithEmail('a@b.com', 'pw');
      await cubit.signUpWithEmail('a@b.com', 'pw');
      await cubit.signInAnonymously();
      await cubit.linkWithProvider(AuthProviderType.google);
      await cubit.sendPasswordResetEmail('a@b.com');
      await cubit.sendEmailVerification();
      stream.add(account);
      await Future<void>.delayed(Duration.zero);
      stream.add(null);
      await Future<void>.delayed(Duration.zero);
      expect(cubit.state.status, AuthStatus.unauthenticated);

      when(() => repo.signInWithEmail('mfa@b.com', 'pw')).thenAnswer(
        (_) async => const Result.error(
          AuthFailure(
            code: AuthFailureCode.mfaChallengeRequired,
            message: 'mfa',
          ),
        ),
      );
      await cubit.signInWithEmail('mfa@b.com', 'pw');
      expect(cubit.state.status, AuthStatus.mfaChallengeRequired);

      when(() => repo.signInWithEmail('bad@b.com', 'pw')).thenAnswer(
        (_) async => const Result.error(
          AuthFailure(
            code: AuthFailureCode.invalidCredentials,
            message: 'bad',
          ),
        ),
      );
      await cubit.signInWithEmail('bad@b.com', 'pw');
      expect(cubit.state.failure?.code, AuthFailureCode.invalidCredentials);
      expect(cubit.state.props.length, 5);
      expect(
        const AuthState(restoredRoute: '/r').copyWith().restoredRoute,
        '/r',
      );
      await cubit.close();

      // Sync hook failure path
      when(() => hook.onSignedIn(account)).thenAnswer(
        (_) async => const Result.error(
          AuthFailure(code: AuthFailureCode.networkError, message: 'sync fail'),
        ),
      );
      final hooked = AuthCubit(repository: repo, syncHook: hook);
      await hooked.signInWithEmail('a@b.com', 'pw');
      expect(hooked.state.failure?.code, AuthFailureCode.networkError);
      await hooked.close();
      await lifecycle.dispose();
    });
  });
}
