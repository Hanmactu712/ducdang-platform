import 'dart:async';

import 'package:firebase_auth/firebase_auth.dart' as fb;
import 'package:flutter/foundation.dart' show kIsWeb;
import '../../../../core.dart';

import '../../domain/entities/auth_entities.dart';
import '../../domain/repositories/auth_repository.dart';

/// Firebase Auth data source implementing email/password, federated sign-in
/// (Google, Facebook, built-in `AppleAuthProvider`), anonymous linking, Web
/// persistence (`LOCAL` vs `NONE`), cross-tab revocation signals, and TOTP/SMS MFA.
///
class FirebaseAuthDatasource implements AuthRepository {
  /// Creates a [FirebaseAuthDatasource].
  FirebaseAuthDatasource({
    required this.config,
    fb.FirebaseAuth? firebaseAuth,
    this.onExternalSignOut,
  }) : _auth = firebaseAuth;

  /// Authentication & MFA configuration.
  final AuthConfig config;

  fb.FirebaseAuth? _auth;
  fb.MultiFactorResolver? _pendingResolver;

  /// Optional callback fired when Web `idTokenChanges` observes sign-out/revocation.
  final Future<void> Function()? onExternalSignOut;

  fb.FirebaseAuth get _firebase => _auth ??= fb.FirebaseAuth.instance;

  /// Applies configured Web persistence (`Persistence.LOCAL` or `Persistence.NONE`).
  Future<void> configurePersistence() async {
    if (!kIsWeb) return;
    final persistence = config.webPersistence == WebAuthPersistenceMode.none
        ? fb.Persistence.NONE
        : fb.Persistence.LOCAL;
    await _firebase.setPersistence(persistence);
  }

  @override
  Stream<AuthAccount?> watchAuthStateChanges() {
    return _firebase.idTokenChanges().map((user) {
      if (user == null) {
        if (onExternalSignOut != null) {
          unawaited(onExternalSignOut!());
        }
        return null;
      }
      return _mapUser(user);
    });
  }

  @override
  Future<Result<AuthAccount, AuthFailure>> signInWithEmail(
    String email,
    String password,
  ) async {
    try {
      final cred = await _firebase.signInWithEmailAndPassword(
        email: email,
        password: password,
      );
      final user = cred.user;
      if (user == null) {
        return const Result.error(
          AuthFailure(
            code: AuthFailureCode.unknown,
            message: 'Missing authenticated user.',
          ),
        );
      }
      return Result.ok(_mapUser(user));
    } on fb.FirebaseAuthMultiFactorException catch (e) {
      _pendingResolver = e.resolver;
      return const Result.error(
        AuthFailure(
          code: AuthFailureCode.mfaChallengeRequired,
          message: 'Second-factor verification required.',
        ),
      );
    } on fb.FirebaseAuthException catch (e) {
      return Result.error(_mapException(e));
    }
  }

  @override
  Future<Result<AuthAccount, AuthFailure>> signUpWithEmail(
    String email,
    String password,
  ) async {
    try {
      final cred = await _firebase.createUserWithEmailAndPassword(
        email: email,
        password: password,
      );
      final user = cred.user;
      if (user == null) {
        return const Result.error(
          AuthFailure(
            code: AuthFailureCode.unknown,
            message: 'Missing created user.',
          ),
        );
      }
      return Result.ok(_mapUser(user));
    } on fb.FirebaseAuthException catch (e) {
      return Result.error(_mapException(e));
    }
  }

  @override
  Future<Result<AuthAccount, AuthFailure>> signInWithProvider(
    AuthProviderType provider,
  ) async {
    try {
      final authProvider = _buildFederatedProvider(provider);
      final cred = kIsWeb
          ? await _firebase.signInWithPopup(authProvider)
          : await _firebase.signInWithProvider(authProvider);
      final user = cred.user;
      if (user == null) {
        return const Result.error(
          AuthFailure(
            code: AuthFailureCode.unknown,
            message: 'Federated sign-in returned no user.',
          ),
        );
      }
      return Result.ok(_mapUser(user));
    } on fb.FirebaseAuthMultiFactorException catch (e) {
      _pendingResolver = e.resolver;
      return const Result.error(
        AuthFailure(
          code: AuthFailureCode.mfaChallengeRequired,
          message: 'Second-factor verification required.',
        ),
      );
    } on fb.FirebaseAuthException catch (e) {
      return Result.error(_mapException(e));
    }
  }

  @override
  Future<Result<AuthAccount, AuthFailure>> signInAnonymously() async {
    try {
      final cred = await _firebase.signInAnonymously();
      final user = cred.user;
      if (user == null) {
        return const Result.error(
          AuthFailure(
            code: AuthFailureCode.unknown,
            message: 'Anonymous sign-in returned no user.',
          ),
        );
      }
      return Result.ok(_mapUser(user));
    } on fb.FirebaseAuthException catch (e) {
      return Result.error(_mapException(e));
    }
  }

  @override
  Future<Result<AuthAccount, AuthFailure>> linkWithProvider(
    AuthProviderType provider,
  ) async {
    final user = _firebase.currentUser;
    if (user == null) {
      return const Result.error(
        AuthFailure(
          code: AuthFailureCode.invalidCredentials,
          message: 'No active session to link.',
        ),
      );
    }
    try {
      final authProvider = _buildFederatedProvider(provider);
      final cred = kIsWeb
          ? await user.linkWithPopup(authProvider)
          : await user.linkWithProvider(authProvider);
      final linked = cred.user ?? user;
      return Result.ok(_mapUser(linked));
    } on fb.FirebaseAuthException catch (e) {
      return Result.error(_mapException(e));
    }
  }

  @override
  Future<Result<void, AuthFailure>> sendEmailVerification() async {
    final user = _firebase.currentUser;
    if (user == null) {
      return const Result.error(
        AuthFailure(
          code: AuthFailureCode.invalidCredentials,
          message: 'No active user.',
        ),
      );
    }
    try {
      await user.sendEmailVerification();
      return const Result.ok(null);
    } on fb.FirebaseAuthException catch (e) {
      return Result.error(_mapException(e));
    }
  }

  @override
  Future<Result<void, AuthFailure>> sendPasswordResetEmail(String email) async {
    try {
      await _firebase.sendPasswordResetEmail(email: email);
      return const Result.ok(null);
    } on fb.FirebaseAuthException catch (e) {
      return Result.error(_mapException(e));
    }
  }

  @override
  Future<Result<void, AuthFailure>> reauthenticateWithPassword(
    String password,
  ) async {
    final user = _firebase.currentUser;
    final email = user?.email;
    if (user == null || email == null) {
      return const Result.error(
        AuthFailure(
          code: AuthFailureCode.invalidCredentials,
          message: 'No email session available for re-authentication.',
        ),
      );
    }
    try {
      final cred = fb.EmailAuthProvider.credential(
        email: email,
        password: password,
      );
      await user.reauthenticateWithCredential(cred);
      return const Result.ok(null);
    } on fb.FirebaseAuthException catch (e) {
      return Result.error(_mapException(e));
    }
  }

  @override
  Future<Result<void, AuthFailure>> reauthenticateWithProvider(
    AuthProviderType provider,
  ) async {
    final user = _firebase.currentUser;
    if (user == null) {
      return const Result.error(
        AuthFailure(
          code: AuthFailureCode.invalidCredentials,
          message: 'No active user.',
        ),
      );
    }
    try {
      final authProvider = _buildFederatedProvider(provider);
      if (kIsWeb) {
        await user.reauthenticateWithPopup(authProvider);
      } else {
        await user.reauthenticateWithProvider(authProvider);
      }
      return const Result.ok(null);
    } on fb.FirebaseAuthException catch (e) {
      return Result.error(_mapException(e));
    }
  }

  @override
  Future<Result<TotpEnrollmentSetup, AuthFailure>> startTotpEnrollment() async {
    final user = _firebase.currentUser;
    if (user == null) {
      return const Result.error(
        AuthFailure(
          code: AuthFailureCode.requiresRecentLogin,
          message: 'Sign in required before enrolling 2FA.',
        ),
      );
    }
    try {
      final session = await user.multiFactor.getSession();
      final secret = await fb.TotpMultiFactorGenerator.generateSecret(session);
      final otpAuthUri = await secret.generateQrCodeUrl(
        accountName: user.email ?? user.uid,
        issuer: 'App',
      );
      return Result.ok(
        TotpEnrollmentSetup(
          secretKey: secret.secretKey,
          otpAuthUri: otpAuthUri,
          sessionHandle: secret,
        ),
      );
    } on fb.FirebaseAuthException catch (e) {
      return Result.error(_mapException(e));
    }
  }

  @override
  Future<Result<MfaFactorInfo, AuthFailure>> confirmTotpEnrollment(
    TotpEnrollmentSetup setup,
    String code,
  ) async {
    final user = _firebase.currentUser;
    if (user == null) {
      return const Result.error(
        AuthFailure(
          code: AuthFailureCode.requiresRecentLogin,
          message: 'No active user.',
        ),
      );
    }
    try {
      final secret = setup.sessionHandle as fb.TotpSecret;
      final assertion =
          await fb.TotpMultiFactorGenerator.getAssertionForEnrollment(
        secret,
        code,
      );
      await user.multiFactor.enroll(assertion, displayName: 'Authenticator');
      return const Result.ok(
        MfaFactorInfo(
          uid: 'totp-enrolled',
          factorType: MfaFactorType.totp,
          displayName: 'Authenticator',
        ),
      );
    } on fb.FirebaseAuthException catch (e) {
      return Result.error(_mapException(e));
    }
  }

  @override
  Future<Result<String, AuthFailure>> startSmsEnrollment(
    String phoneNumber,
  ) async {
    if (!config.mfa.enableSmsFactor) {
      return const Result.error(
        AuthFailure(
          code: AuthFailureCode.smsRecaptchaBlocked,
          message: 'SMS 2FA is disabled by host configuration.',
        ),
      );
    }
    final user = _firebase.currentUser;
    if (user == null) {
      return const Result.error(
        AuthFailure(
          code: AuthFailureCode.requiresRecentLogin,
          message: 'No active user.',
        ),
      );
    }
    final completer = Completer<Result<String, AuthFailure>>();
    try {
      final session = await user.multiFactor.getSession();
      await _firebase.verifyPhoneNumber(
        multiFactorSession: session,
        phoneNumber: phoneNumber,
        verificationCompleted: (_) {},
        verificationFailed: (e) {
          if (!completer.isCompleted) {
            completer.complete(Result.error(_mapException(e)));
          }
        },
        codeSent: (verificationId, _) {
          if (!completer.isCompleted) {
            completer.complete(Result.ok(verificationId));
          }
        },
        codeAutoRetrievalTimeout: (verificationId) {
          if (!completer.isCompleted) {
            completer.complete(Result.ok(verificationId));
          }
        },
      );
    } on fb.FirebaseAuthException catch (e) {
      if (!completer.isCompleted) {
        completer.complete(Result.error(_mapException(e)));
      }
    } on Object {
      if (!completer.isCompleted) {
        completer.complete(
          const Result.error(
            AuthFailure(
              code: AuthFailureCode.smsRecaptchaBlocked,
              message: 'SMS verification blocked by browser policy or blocker.',
            ),
          ),
        );
      }
    }
    return completer.future;
  }

  @override
  Future<Result<MfaFactorInfo, AuthFailure>> confirmSmsEnrollment(
    String verificationId,
    String smsCode,
  ) async {
    final user = _firebase.currentUser;
    if (user == null) {
      return const Result.error(
        AuthFailure(
          code: AuthFailureCode.requiresRecentLogin,
          message: 'No active user.',
        ),
      );
    }
    try {
      final cred = fb.PhoneAuthProvider.credential(
        verificationId: verificationId,
        smsCode: smsCode,
      );
      final assertion = fb.PhoneMultiFactorGenerator.getAssertion(cred);
      await user.multiFactor.enroll(assertion, displayName: 'SMS');
      return const Result.ok(
        MfaFactorInfo(
          uid: 'sms-enrolled',
          factorType: MfaFactorType.sms,
          displayName: 'SMS',
        ),
      );
    } on fb.FirebaseAuthException catch (e) {
      return Result.error(_mapException(e));
    }
  }

  @override
  Future<Result<String, AuthFailure>> startSmsMfaChallenge(
    String factorUid,
  ) async {
    final resolver = _pendingResolver;
    if (resolver == null) {
      return const Result.error(
        AuthFailure(
          code: AuthFailureCode.invalidCredentials,
          message: 'No pending MFA sign-in challenge.',
        ),
      );
    }
    final hint = resolver.hints
        .whereType<fb.PhoneMultiFactorInfo>()
        .where((h) => h.uid == factorUid)
        .firstOrNull;
    if (hint == null) {
      return const Result.error(
        AuthFailure(
          code: AuthFailureCode.unknown,
          message: 'SMS factor not found on pending challenge.',
        ),
      );
    }
    final completer = Completer<Result<String, AuthFailure>>();
    try {
      await _firebase.verifyPhoneNumber(
        multiFactorSession: resolver.session,
        multiFactorInfo: hint,
        verificationCompleted: (_) {},
        verificationFailed: (e) {
          if (!completer.isCompleted) {
            completer.complete(Result.error(_mapException(e)));
          }
        },
        codeSent: (verificationId, _) {
          if (!completer.isCompleted) {
            completer.complete(Result.ok(verificationId));
          }
        },
        codeAutoRetrievalTimeout: (verificationId) {
          if (!completer.isCompleted) {
            completer.complete(Result.ok(verificationId));
          }
        },
      );
    } on fb.FirebaseAuthException catch (e) {
      if (!completer.isCompleted) {
        completer.complete(Result.error(_mapException(e)));
      }
    }
    return completer.future;
  }

  @override
  Future<Result<AuthAccount, AuthFailure>> resolveMfaChallenge({
    required String factorUid,
    required String code,
    String? verificationId,
  }) async {
    final resolver = _pendingResolver;
    if (resolver == null) {
      return const Result.error(
        AuthFailure(
          code: AuthFailureCode.invalidCredentials,
          message: 'No pending MFA sign-in challenge.',
        ),
      );
    }
    try {
      final fb.MultiFactorAssertion assertion;
      if (verificationId != null && verificationId.isNotEmpty) {
        final cred = fb.PhoneAuthProvider.credential(
          verificationId: verificationId,
          smsCode: code,
        );
        assertion = fb.PhoneMultiFactorGenerator.getAssertion(cred);
      } else {
        assertion = await fb.TotpMultiFactorGenerator.getAssertionForSignIn(
          factorUid,
          code,
        );
      }
      final userCred = await resolver.resolveSignIn(assertion);
      _pendingResolver = null;
      final user = userCred.user;
      if (user == null) {
        return const Result.error(
          AuthFailure(
            code: AuthFailureCode.unknown,
            message: 'MFA resolution returned no user.',
          ),
        );
      }
      return Result.ok(_mapUser(user));
    } on fb.FirebaseAuthException catch (e) {
      return Result.error(_mapException(e));
    }
  }

  @override
  Future<Result<List<MfaFactorInfo>, AuthFailure>> listEnrolledFactors() async {
    final user = _firebase.currentUser;
    if (user == null) {
      return const Result.ok(<MfaFactorInfo>[]);
    }
    final enrolled = await user.multiFactor.getEnrolledFactors();
    return Result.ok(
      enrolled
          .map(
            (f) => MfaFactorInfo(
              uid: f.uid,
              factorType: f.factorId == 'phone'
                  ? MfaFactorType.sms
                  : MfaFactorType.totp,
              displayName: f.displayName ?? f.factorId,
              enrolledAtUtc: DateTime.fromMillisecondsSinceEpoch(
                (f.enrollmentTimestamp * 1000).round(),
                isUtc: true,
              ),
            ),
          )
          .toList(growable: false),
    );
  }

  @override
  Future<Result<void, AuthFailure>> unenrollFactor(String factorUid) async {
    final user = _firebase.currentUser;
    if (user == null) {
      return const Result.error(
        AuthFailure(
          code: AuthFailureCode.requiresRecentLogin,
          message: 'No active user.',
        ),
      );
    }
    try {
      await user.multiFactor.unenroll(factorUid: factorUid);
      return const Result.ok(null);
    } on fb.FirebaseAuthException catch (e) {
      return Result.error(_mapException(e));
    }
  }

  @override
  Future<void> signOut() async {
    _pendingResolver = null;
    await _firebase.signOut();
  }

  fb.AuthProvider _buildFederatedProvider(AuthProviderType provider) =>
      switch (provider) {
        AuthProviderType.google => fb.GoogleAuthProvider(),
        AuthProviderType.facebook => fb.FacebookAuthProvider(),
        AuthProviderType.apple => fb.AppleAuthProvider(),
        AuthProviderType.emailPassword ||
        AuthProviderType.anonymous =>
          throw UnsupportedError('Not a federated provider: $provider'),
      };

  AuthAccount _mapUser(fb.User user) {
    final providers = user.providerData
        .map(
          (p) => switch (p.providerId) {
            'google.com' => AuthProviderType.google,
            'facebook.com' => AuthProviderType.facebook,
            'apple.com' => AuthProviderType.apple,
            'password' => AuthProviderType.emailPassword,
            _ => AuthProviderType.anonymous,
          },
        )
        .toList(growable: false);
    final email = user.email;
    final masked = email != null && email.contains('@')
        ? '${email.substring(0, 1)}***@${email.split('@').last}'
        : user.uid;
    return AuthAccount(
      uid: user.uid,
      isAnonymous: user.isAnonymous,
      emailVerified: user.emailVerified,
      maskedIdentifier: masked,
      displayName: user.displayName,
      photoUrl: user.photoURL,
      providers: providers,
    );
  }

  AuthFailure _mapException(fb.FirebaseAuthException e) => switch (e.code) {
        'invalid-credential' ||
        'wrong-password' ||
        'user-not-found' =>
          const AuthFailure(
            code: AuthFailureCode.invalidCredentials,
            message: 'Invalid email or password.',
          ),
        'invalid-verification-code' || 'session-expired' => const AuthFailure(
            code: AuthFailureCode.invalidOtpCode,
            message: 'Verification code is invalid or expired.',
          ),
        'requires-recent-login' => const AuthFailure(
            code: AuthFailureCode.requiresRecentLogin,
            message: 'Please re-authenticate before modifying 2FA settings.',
          ),
        'too-many-requests' => const AuthFailure(
            code: AuthFailureCode.rateLimited,
            message: 'Too many attempts. Please try again later.',
          ),
        'network-request-failed' => const AuthFailure(
            code: AuthFailureCode.networkError,
            message: 'Network error while communicating with auth service.',
          ),
        _ => AuthFailure(
            code: AuthFailureCode.unknown,
            message: e.message ?? 'Authentication failed.',
          ),
      };
}
