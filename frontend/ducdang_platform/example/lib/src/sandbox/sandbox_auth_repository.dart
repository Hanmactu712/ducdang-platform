import 'dart:async';

import 'package:ducdang_platform/ducdang_platform.dart';

/// Deterministic in-memory [AuthRepository] powering the offline example app.
///
/// Supports email sign-in/register, federated providers, anonymous guest
/// sessions, provider linking, email verification, TOTP/SMS 2FA enrollment and
/// challenges (code `'123456'`), re-authentication, and pending deletion state.
class SandboxAuthRepository implements AuthRepository {
  /// Creates a [SandboxAuthRepository].
  new({
    ClockProvider clock = defaultSystemClock,
    this.requiresReauthForMfa = false,
  }) : _clock = clock;

  final ClockProvider _clock;
  final StreamController<AuthAccount?> _controller =
      StreamController<AuthAccount?>.broadcast();

  /// When `true`, starting TOTP enrollment or unenrolling triggers
  /// [AuthFailureCode.requiresRecentLogin] until re-authenticated.
  bool requiresReauthForMfa;

  AuthAccount? _currentAccount;
  final List<MfaFactorInfo> _factors = <MfaFactorInfo>[
    MfaFactorInfo(
      uid: 'totp-demo-1',
      factorType: MfaFactorType.totp,
      displayName: 'Authenticator App',
      enrolledAtUtc: DateTime.utc(2026, 12, 20),
    ),
  ];

  /// Current active account snapshot, if signed in.
  AuthAccount? get currentAccount => _currentAccount;

  /// Forces a preset demo account state for interactive previewing.
  void setSimulatedAccount(AuthAccount? account) {
    _currentAccount = account;
    if (account != null) {
      _factors
        ..clear()
        ..addAll(account.enrolledFactors);
    }
    _emit(account);
  }

  /// Convenience helper producing a verified permanent account with 2FA.
  AuthAccount buildSampleAccount({
    bool isAnonymous = false,
    bool emailVerified = true,
    bool withMfa = true,
    bool pendingDeletion = false,
  }) {
    return AuthAccount(
      uid: isAnonymous ? 'anon-showcase-01' : 'usr-showcase-01',
      isAnonymous: isAnonymous,
      emailVerified: !isAnonymous && emailVerified,
      maskedIdentifier: isAnonymous ? 'guest@sandbox' : 'd***@example.com',
      displayName: isAnonymous ? 'Guest Explorer' : 'Duc Dang (Sandbox)',
      providers: isAnonymous
          ? const <AuthProviderType>[AuthProviderType.anonymous]
          : const <AuthProviderType>[
              AuthProviderType.emailPassword,
              AuthProviderType.google,
            ],
      enrolledFactors: withMfa && !isAnonymous
          ? List<MfaFactorInfo>.unmodifiable(_factors)
          : const <MfaFactorInfo>[],
      deletionStatus: pendingDeletion
          ? AccountDeletionStatus.pendingDeletion
          : AccountDeletionStatus.active,
      scheduledDeletionAtUtc: pendingDeletion
          ? _clock().add(const Duration(days: 14))
          : null,
    );
  }

  void _emit(AuthAccount? account) {
    if (!_controller.isClosed) {
      _controller.add(account);
    }
  }

  @override
  Stream<AuthAccount?> watchAuthStateChanges() => _controller.stream;

  @override
  Future<Result<AuthAccount, AuthFailure>> signInWithEmail(
    String email,
    String password,
  ) async {
    if (email.trim().isEmpty || password.length < 4) {
      return const Result.error(
        AuthFailure(
          code: AuthFailureCode.invalidCredentials,
          message: 'Enter a valid email and at least 4 characters (sandbox).',
        ),
      );
    }
    if (email.toLowerCase().contains('mfa')) {
      return const Result.error(
        AuthFailure(
          code: AuthFailureCode.mfaChallengeRequired,
          message: 'Second-factor code required. Use demo code 123456.',
        ),
      );
    }
    final masked = PiiSanitizer.sanitizeText(email);
    final account = AuthAccount(
      uid: 'usr-email-01',
      isAnonymous: false,
      emailVerified: true,
      maskedIdentifier: masked,
      displayName: 'Sandbox Member',
      providers: const <AuthProviderType>[AuthProviderType.emailPassword],
      enrolledFactors: List<MfaFactorInfo>.unmodifiable(_factors),
    );
    _currentAccount = account;
    _emit(account);
    return Result.ok(account);
  }

  @override
  Future<Result<AuthAccount, AuthFailure>> signUpWithEmail(
    String email,
    String password,
  ) async {
    if (!PlatformInputValidators.isValidEmail(email) || password.length < 6) {
      return const Result.error(
        AuthFailure(
          code: AuthFailureCode.invalidCredentials,
          message: 'Provide a valid email and 6+ character password.',
        ),
      );
    }
    final account = AuthAccount(
      uid: 'usr-new-01',
      isAnonymous: false,
      emailVerified: false,
      maskedIdentifier: PiiSanitizer.sanitizeText(email),
      displayName: 'New Sandbox User',
      providers: const <AuthProviderType>[AuthProviderType.emailPassword],
    );
    _currentAccount = account;
    _emit(account);
    return Result.ok(account);
  }

  @override
  Future<Result<AuthAccount, AuthFailure>> signInWithProvider(
    AuthProviderType provider,
  ) async {
    final account = AuthAccount(
      uid: 'usr-${provider.name}-01',
      isAnonymous: false,
      emailVerified: true,
      maskedIdentifier: '${provider.name}@sandbox',
      displayName: 'Signed in with ${provider.name}',
      providers: <AuthProviderType>[provider],
      enrolledFactors: List<MfaFactorInfo>.unmodifiable(_factors),
    );
    _currentAccount = account;
    _emit(account);
    return Result.ok(account);
  }

  @override
  Future<Result<AuthAccount, AuthFailure>> signInAnonymously() async {
    final account = buildSampleAccount(isAnonymous: true, withMfa: false);
    _currentAccount = account;
    _emit(account);
    return Result.ok(account);
  }

  @override
  Future<Result<AuthAccount, AuthFailure>> linkWithProvider(
    AuthProviderType provider,
  ) async {
    final existing = _currentAccount ?? buildSampleAccount(isAnonymous: true);
    final providers = <AuthProviderType>{
      ...existing.providers.where((p) => p != AuthProviderType.anonymous),
      provider,
    }.toList(growable: false);
    final updated = AuthAccount(
      uid: existing.uid,
      isAnonymous: false,
      emailVerified: true,
      maskedIdentifier: 'linked-${provider.name}@sandbox',
      displayName: 'Linked (${provider.name})',
      providers: providers,
      enrolledFactors: existing.enrolledFactors,
    );
    _currentAccount = updated;
    _emit(updated);
    return Result.ok(updated);
  }

  @override
  Future<Result<void, AuthFailure>> sendEmailVerification() async =>
      const Result.ok(null);

  @override
  Future<Result<void, AuthFailure>> sendPasswordResetEmail(String email) async {
    if (!PlatformInputValidators.isValidEmail(email)) {
      return const Result.error(
        AuthFailure(
          code: AuthFailureCode.invalidCredentials,
          message: 'Please enter a valid email address.',
        ),
      );
    }
    return const Result.ok(null);
  }

  @override
  Future<Result<void, AuthFailure>> reauthenticateWithPassword(
    String password,
  ) async {
    requiresReauthForMfa = false;
    return const Result.ok(null);
  }

  @override
  Future<Result<void, AuthFailure>> reauthenticateWithProvider(
    AuthProviderType provider,
  ) async {
    requiresReauthForMfa = false;
    return const Result.ok(null);
  }

  @override
  Future<Result<TotpEnrollmentSetup, AuthFailure>> startTotpEnrollment() async {
    if (requiresReauthForMfa) {
      return const Result.error(
        AuthFailure(
          code: AuthFailureCode.requiresRecentLogin,
          message: 'Please re-authenticate before enrolling a new 2FA factor.',
        ),
      );
    }
    return const Result.ok(
      TotpEnrollmentSetup(
        secretKey: 'JBSWY3DPEHPK3PXP',
        otpAuthUri: 'otpauth://totp/DucDangPlatform:demo@sandbox?secret=JBSWY3DPEHPK3PXP&issuer=DucDangPlatform',
        sessionHandle: 'sandbox-totp-session',
      ),
    );
  }

  @override
  Future<Result<MfaFactorInfo, AuthFailure>> confirmTotpEnrollment(
    TotpEnrollmentSetup setup,
    String code,
  ) async {
    if (code.trim() != '123456') {
      return const Result.error(
        AuthFailure(
          code: AuthFailureCode.invalidOtpCode,
          message: 'Invalid sandbox OTP. Use 123456.',
        ),
      );
    }
    final factor = MfaFactorInfo(
      uid: 'totp-${_factors.length + 1}',
      factorType: MfaFactorType.totp,
      displayName: 'Authenticator #${_factors.length + 1}',
      enrolledAtUtc: _clock(),
    );
    _factors.add(factor);
    return Result.ok(factor);
  }

  @override
  Future<Result<String, AuthFailure>> startSmsEnrollment(
    String phoneNumber,
  ) async => const Result.ok('sandbox-sms-verify-01');

  @override
  Future<Result<MfaFactorInfo, AuthFailure>> confirmSmsEnrollment(
    String verificationId,
    String smsCode,
  ) async {
    if (smsCode.trim() != '123456') {
      return const Result.error(
        AuthFailure(
          code: AuthFailureCode.invalidOtpCode,
          message: 'Invalid sandbox SMS code. Use 123456.',
        ),
      );
    }
    final factor = MfaFactorInfo(
      uid: 'sms-${_factors.length + 1}',
      factorType: MfaFactorType.sms,
      displayName: 'SMS Backup',
      enrolledAtUtc: _clock(),
    );
    _factors.add(factor);
    return Result.ok(factor);
  }

  @override
  Future<Result<String, AuthFailure>> startSmsMfaChallenge(
    String factorUid,
  ) async => const Result.ok('sandbox-sms-challenge-01');

  @override
  Future<Result<AuthAccount, AuthFailure>> resolveMfaChallenge({
    required String factorUid,
    required String code,
    String? verificationId,
  }) async {
    if (code.trim() != '123456') {
      return const Result.error(
        AuthFailure(
          code: AuthFailureCode.invalidOtpCode,
          message: 'Invalid sandbox OTP code. Enter 123456.',
        ),
      );
    }
    final account = buildSampleAccount();
    _currentAccount = account;
    _emit(account);
    return Result.ok(account);
  }

  @override
  Future<Result<List<MfaFactorInfo>, AuthFailure>>
  listEnrolledFactors() async =>
      Result.ok(List<MfaFactorInfo>.unmodifiable(_factors));

  @override
  Future<Result<void, AuthFailure>> unenrollFactor(String factorUid) async {
    if (requiresReauthForMfa) {
      return const Result.error(
        AuthFailure(
          code: AuthFailureCode.requiresRecentLogin,
          message: 'Please re-authenticate before removing a 2FA factor.',
        ),
      );
    }
    _factors.removeWhere((f) => f.uid == factorUid);
    return const Result.ok(null);
  }

  @override
  Future<void> signOut() async {
    _currentAccount = null;
    _emit(null);
  }

  /// Disposes the auth state stream.
  Future<void> dispose() => _controller.close();
}

/// Deterministic [LocalAuthAdapter] for the example `InactivityLockGate` demo.
class SandboxLocalAuthAdapter implements LocalAuthAdapter {
  /// Creates a [SandboxLocalAuthAdapter].
  new({this.shouldSucceed = true});

  /// Controls whether biometric/PIN verification resolves as authenticated.
  bool shouldSucceed;

  @override
  Future<bool> authenticate({required String localizedReason}) async =>
      shouldSucceed;
}
