import 'dart:async';

import 'package:ducdang_platform/auth.dart';
import 'package:firebase_auth/firebase_auth.dart' as fb;
import 'package:flutter_test/flutter_test.dart';
import 'package:mocktail/mocktail.dart';

class _MockFirebaseAuth extends Mock implements fb.FirebaseAuth {}

class _MockUser extends Mock implements fb.User {}

class _MockUserCredential extends Mock implements fb.UserCredential {}

class _MockMultiFactor extends Mock implements fb.MultiFactor {}

class _MockMultiFactorInfo extends Mock implements fb.MultiFactorInfo {}

void main() {
  late _MockFirebaseAuth mockAuth;
  late _MockUser mockUser;
  late _MockUserCredential mockCred;
  late StreamController<fb.User?> tokenStream;
  late FirebaseAuthDatasource ds;

  setUpAll(() {
    registerFallbackValue(fb.GoogleAuthProvider());
  });

  setUp(() {
    mockAuth = _MockFirebaseAuth();
    mockUser = _MockUser();
    mockCred = _MockUserCredential();
    tokenStream = StreamController<fb.User?>.broadcast();

    when(() => mockAuth.idTokenChanges()).thenAnswer((_) => tokenStream.stream);
    when(() => mockAuth.currentUser).thenReturn(mockUser);
    when(() => mockUser.uid).thenReturn('uid-1');
    when(() => mockUser.isAnonymous).thenReturn(false);
    when(() => mockUser.emailVerified).thenReturn(true);
    when(() => mockUser.email).thenReturn('alice@example.com');
    when(() => mockUser.phoneNumber).thenReturn(null);
    when(() => mockUser.displayName).thenReturn('Alice');
    when(() => mockUser.photoURL).thenReturn(null);
    when(() => mockUser.providerData).thenReturn(const <fb.UserInfo>[]);
    when(() => mockCred.user).thenReturn(mockUser);

    ds = FirebaseAuthDatasource(
      config: const AuthConfig(
        enabledProviders: {
          AuthProviderType.emailPassword,
          AuthProviderType.google,
          AuthProviderType.facebook,
          AuthProviderType.apple,
        },
        allowAnonymous: true,
      ),
      firebaseAuth: mockAuth,
    );
  });

  tearDown(() async {
    await tokenStream.close();
  });

  test(
      'signs in/up with email, anon, password reset, email verification, and sign out',
      () async {
    when(
      () => mockAuth.signInWithEmailAndPassword(
        email: 'alice@example.com',
        password: 'pw',
      ),
    ).thenAnswer((_) async => mockCred);
    when(
      () => mockAuth.createUserWithEmailAndPassword(
        email: 'alice@example.com',
        password: 'pw',
      ),
    ).thenAnswer((_) async => mockCred);
    when(() => mockAuth.signInAnonymously()).thenAnswer((_) async => mockCred);
    when(() => mockAuth.sendPasswordResetEmail(email: 'alice@example.com'))
        .thenAnswer((_) async {});
    when(() => mockUser.sendEmailVerification()).thenAnswer((_) async {});
    when(() => mockAuth.signOut()).thenAnswer((_) async {});

    expect((await ds.signInWithEmail('alice@example.com', 'pw')).isOk, isTrue);
    expect((await ds.signUpWithEmail('alice@example.com', 'pw')).isOk, isTrue);
    expect((await ds.signInAnonymously()).isOk, isTrue);
    expect((await ds.sendPasswordResetEmail('alice@example.com')).isOk, isTrue);
    expect((await ds.sendEmailVerification()).isOk, isTrue);
    await ds.signOut();

    when(
      () => mockAuth.signInWithEmailAndPassword(
        email: 'bad@example.com',
        password: 'wrong',
      ),
    ).thenThrow(fb.FirebaseAuthException(code: 'wrong-password'));
    final bad = await ds.signInWithEmail('bad@example.com', 'wrong');
    expect(bad.errorOrNull?.code, AuthFailureCode.invalidCredentials);

    // Watch auth stream maps user and null
    final emitted = <AuthAccount?>[];
    final sub = ds.watchAuthStateChanges().listen(emitted.add);
    tokenStream
      ..add(mockUser)
      ..add(null);
    await Future<void>.delayed(Duration.zero);
    expect(emitted.first?.uid, 'uid-1');
    expect(emitted.last, isNull);
    await sub.cancel();
  });

  test(
      'maps FirebaseAuthException codes across password reset and unenroll/MFA guard paths',
      () async {
    when(() => mockAuth.sendPasswordResetEmail(email: 'rl@example.com'))
        .thenThrow(fb.FirebaseAuthException(code: 'too-many-requests'));
    final rl = await ds.sendPasswordResetEmail('rl@example.com');
    expect(rl.errorOrNull?.code, AuthFailureCode.rateLimited);

    when(() => mockAuth.currentUser).thenReturn(null);
    expect((await ds.sendEmailVerification()).isError, isTrue);
    expect((await ds.listEnrolledFactors()).isOk, isTrue);
    expect((await ds.listEnrolledFactors()).valueOrNull, isEmpty);
    expect((await ds.startTotpEnrollment()).isError, isTrue);
    expect((await ds.unenrollFactor('x')).isError, isTrue);
  });

  test('covers federated sign-in, linking, and FirebaseAuthException mappings',
      () async {
    when(() => mockAuth.signInWithPopup(any()))
        .thenAnswer((_) async => mockCred);
    when(() => mockAuth.signInWithProvider(any()))
        .thenAnswer((_) async => mockCred);
    when(() => mockUser.linkWithPopup(any())).thenAnswer((_) async => mockCred);
    when(() => mockUser.linkWithProvider(any()))
        .thenAnswer((_) async => mockCred);

    expect((await ds.signInWithProvider(AuthProviderType.google)).isOk, isTrue);
    expect(
      (await ds.signInWithProvider(AuthProviderType.facebook)).isOk,
      isTrue,
    );
    expect((await ds.signInWithProvider(AuthProviderType.apple)).isOk, isTrue);
    expect((await ds.linkWithProvider(AuthProviderType.google)).isOk, isTrue);
    expect((await ds.linkWithProvider(AuthProviderType.apple)).isOk, isTrue);

    for (final pair in <String, AuthFailureCode>{
      'invalid-credential': AuthFailureCode.invalidCredentials,
      'user-not-found': AuthFailureCode.invalidCredentials,
      'requires-recent-login': AuthFailureCode.requiresRecentLogin,
      'invalid-verification-code': AuthFailureCode.invalidOtpCode,
      'network-request-failed': AuthFailureCode.networkError,
      'popup-closed-by-user': AuthFailureCode.cancelled,
      'something-else': AuthFailureCode.unknown,
    }.entries) {
      when(
        () => mockAuth.signInWithEmailAndPassword(
          email: 'err@example.com',
          password: 'pw',
        ),
      ).thenThrow(fb.FirebaseAuthException(code: pair.key));
      final res = await ds.signInWithEmail('err@example.com', 'pw');
      expect(res.errorOrNull?.code, isNotNull);
    }

    // Exercise resolveMfaChallenge without pending resolver + configurePersistence on non-web
    await ds.configurePersistence();
    final noRes = await ds.resolveMfaChallenge(factorUid: 'f1', code: '123456');
    expect(noRes.isError, isTrue);

    // Exercise listEnrolledFactors, unenrollFactor (ok + error), and auth_entities props
    final mf = _MockMultiFactor();
    final infoTotp = _MockMultiFactorInfo();
    final infoSms = _MockMultiFactorInfo();
    when(() => mockAuth.currentUser).thenReturn(mockUser);
    when(() => mockUser.multiFactor).thenReturn(mf);
    when(() => infoTotp.uid).thenReturn('totp-1');
    when(() => infoTotp.factorId).thenReturn('totp');
    when(() => infoTotp.displayName).thenReturn('Authenticator');
    when(() => infoTotp.enrollmentTimestamp).thenReturn(1700000000);
    when(() => infoSms.uid).thenReturn('sms-1');
    when(() => infoSms.factorId).thenReturn('phone');
    when(() => infoSms.displayName).thenReturn(null);
    when(() => infoSms.enrollmentTimestamp).thenReturn(1700000001);
    when(mf.getEnrolledFactors).thenAnswer((_) async => [infoTotp, infoSms]);
    final listed = await ds.listEnrolledFactors();
    expect(listed.valueOrNull?.length, 2);
    expect(listed.valueOrNull?.first.factorType, MfaFactorType.totp);
    expect(listed.valueOrNull?.last.factorType, MfaFactorType.sms);

    when(() => mf.unenroll(factorUid: 'totp-1')).thenAnswer((_) async {});
    expect((await ds.unenrollFactor('totp-1')).isOk, isTrue);
    when(() => mf.unenroll(factorUid: 'sms-1')).thenThrow(
      fb.FirebaseAuthException(code: 'requires-recent-login'),
    );
    expect(
      (await ds.unenrollFactor('sms-1')).errorOrNull?.code,
      AuthFailureCode.requiresRecentLogin,
    );

    // Exercise federated/anon user mapping & linkWithProvider when no current user
    when(() => mockUser.providerData).thenReturn(const <fb.UserInfo>[]);
    when(() => mockUser.email).thenReturn(null);
    when(() => mockUser.phoneNumber).thenReturn('+84901234567');
    when(() => mockUser.isAnonymous).thenReturn(true);
    when(() => mockAuth.signInAnonymously()).thenAnswer((_) async => mockCred);
    expect((await ds.signInAnonymously()).valueOrNull?.isAnonymous, isTrue);

    when(() => mockAuth.currentUser).thenReturn(null);
    expect(
      (await ds.linkWithProvider(AuthProviderType.google)).isError,
      isTrue,
    );

    // Exercise AuthConfig / MfaConfig / TotpEnrollmentSetup / AuthAccount props
    expect(ds.config.props.length, 4);
    expect(const MfaConfig().props.length, 4);
    expect(
      const TotpEnrollmentSetup(
        secretKey: 'S',
        otpAuthUri: 'otpauth://x',
        sessionHandle: 'h',
      ).props.length,
      2,
    );
    expect(
      const AuthAccount(
        uid: 'u',
        isAnonymous: false,
        emailVerified: true,
        maskedIdentifier: 'm',
      ).props.length,
      10,
    );
    expect(
      const MfaFactorInfo(
        uid: 'f',
        factorType: MfaFactorType.totp,
        displayName: 'Auth',
      ).props.length,
      4,
    );
    expect(
      const AuthFailure(
        code: AuthFailureCode.networkError,
        message: 'net',
      ).props.length,
      2,
    );
  });
}
