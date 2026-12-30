import '../../../../core.dart';

import '../entities/auth_entities.dart';

/// Host hook executed after sign-in and before sign-out to sync profile/state.
///
abstract interface class AuthSyncHook {
  /// Invoked after authentication completes to hydrate/sync host state.
  Future<Result<AuthAccount, AuthFailure>> onSignedIn(AuthAccount account);

  /// Invoked immediately prior to clearing authentication credentials.
  Future<void> onBeforeSignOut();
}

/// Decoupled authentication and 2FA/MFA repository contract.
///
abstract interface class AuthRepository {
  /// Emits account updates on sign-in, sign-out, and cross-tab revocation.
  Stream<AuthAccount?> watchAuthStateChanges();

  /// Signs in with email and password.
  Future<Result<AuthAccount, AuthFailure>> signInWithEmail(
    String email,
    String password,
  );

  /// Registers a new permanent account with email and password.
  Future<Result<AuthAccount, AuthFailure>> signUpWithEmail(
    String email,
    String password,
  );

  /// Signs in with a federated provider (Google, Facebook, built-in Apple).
  Future<Result<AuthAccount, AuthFailure>> signInWithProvider(
    AuthProviderType provider,
  );

  /// Starts an anonymous guest session.
  Future<Result<AuthAccount, AuthFailure>> signInAnonymously();

  /// Links a permanent federated provider to the current anonymous account.
  Future<Result<AuthAccount, AuthFailure>> linkWithProvider(
    AuthProviderType provider,
  );

  /// Sends an email verification link.
  Future<Result<void, AuthFailure>> sendEmailVerification();

  /// Sends a password reset email.
  Future<Result<void, AuthFailure>> sendPasswordResetEmail(String email);

  /// Re-authenticates the active user with password prior to sensitive actions.
  Future<Result<void, AuthFailure>> reauthenticateWithPassword(String password);

  /// Re-authenticates the active user with a federated provider.
  Future<Result<void, AuthFailure>> reauthenticateWithProvider(
    AuthProviderType provider,
  );

  /// Begins TOTP authenticator enrollment.
  Future<Result<TotpEnrollmentSetup, AuthFailure>> startTotpEnrollment();

  /// Confirms TOTP enrollment using a 6-digit code.
  Future<Result<MfaFactorInfo, AuthFailure>> confirmTotpEnrollment(
    TotpEnrollmentSetup setup,
    String code,
  );

  /// Begins optional SMS OTP factor enrollment.
  Future<Result<String, AuthFailure>> startSmsEnrollment(String phoneNumber);

  /// Confirms SMS OTP factor enrollment.
  Future<Result<MfaFactorInfo, AuthFailure>> confirmSmsEnrollment(
    String verificationId,
    String smsCode,
  );

  /// Triggers a challenge SMS OTP via `MultiFactorResolver.session`.
  Future<Result<String, AuthFailure>> startSmsMfaChallenge(String factorUid);

  /// Resolves an active 2FA sign-in challenge (`verificationId` required for SMS).
  Future<Result<AuthAccount, AuthFailure>> resolveMfaChallenge({
    required String factorUid,
    required String code,
    String? verificationId,
  });

  /// Lists all enrolled 2FA factors for the current user.
  Future<Result<List<MfaFactorInfo>, AuthFailure>> listEnrolledFactors();

  /// Unenrolls a factor (requires recent re-authentication).
  Future<Result<void, AuthFailure>> unenrollFactor(String factorUid);

  /// Signs out and clears session state.
  Future<void> signOut();
}
