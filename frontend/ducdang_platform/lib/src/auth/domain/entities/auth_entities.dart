import 'package:equatable/equatable.dart';
import 'package:meta/meta.dart';

/// Supported authentication provider types.
///
enum AuthProviderType {
  /// Email and password credential provider.
  emailPassword,

  /// Google OAuth federated provider.
  google,

  /// Facebook federated provider.
  facebook,

  /// Apple Sign-In via Firebase built-in `AppleAuthProvider`.
  apple,

  /// Anonymous guest session.
  anonymous,
}

/// Supported 2FA/MFA factor types.
///
enum MfaFactorType {
  /// TOTP authenticator app (default cross-platform factor).
  totp,

  /// Optional SMS OTP factor (disabled by default to preserve no-CDN CSP).
  sms,
}

/// Per-app 2FA/MFA enforcement policy.
///
enum MfaPolicy {
  /// Users may opt in to 2FA voluntarily (default for consumer apps).
  optional,

  /// Permanent verified accounts must enroll at least one factor before protected routes.
  mandatory,
}

/// Firebase Auth Web persistence mode.
///
enum WebAuthPersistenceMode {
  /// Consumer Web mode using Firebase Auth `Persistence.LOCAL`.
  local,

  /// High-security admin Web mode using `Persistence.NONE` (memory-only).
  none,
}

/// Account lifecycle deletion status.
///
enum AccountDeletionStatus {
  /// Account is active.
  active,

  /// Account is inside the grace window prior to permanent deletion.
  pendingDeletion,

  /// Account has been permanently deleted.
  permanentlyDeleted,
}

/// Enrolled 2FA factor metadata.
///
@immutable
class MfaFactorInfo extends Equatable {
  /// Creates an [MfaFactorInfo].
  const MfaFactorInfo({
    required this.uid,
    required this.factorType,
    required this.displayName,
    this.enrolledAtUtc,
  });

  /// Provider-assigned factor UID.
  final String uid;

  /// Factor mechanism.
  final MfaFactorType factorType;

  /// User-facing label (e.g. `'Authenticator'`).
  final String displayName;

  /// Optional UTC enrollment timestamp.
  final DateTime? enrolledAtUtc;

  @override
  List<Object?> get props => [uid, factorType, displayName, enrolledAtUtc];
}

/// TOTP enrollment setup payload displayed during 2FA setup.
///
@immutable
class TotpEnrollmentSetup extends Equatable {
  /// Creates a [TotpEnrollmentSetup].
  const TotpEnrollmentSetup({
    required this.secretKey,
    required this.otpAuthUri,
    required this.sessionHandle,
  });

  /// Base32 manual setup key.
  final String secretKey;

  /// `otpauth://` URI rendered as a QR code.
  final String otpAuthUri;

  /// Opaque underlying MFA secret/session handle required during confirmation.
  final Object sessionHandle;

  @override
  List<Object?> get props => [secretKey, otpAuthUri];
}

/// Immutable authenticated account projection with PII-masked identifier.
///
@immutable
class AuthAccount extends Equatable {
  /// Creates an [AuthAccount].
  const AuthAccount({
    required this.uid,
    required this.isAnonymous,
    required this.emailVerified,
    required this.maskedIdentifier,
    this.displayName,
    this.photoUrl,
    this.providers = const <AuthProviderType>[],
    this.enrolledFactors = const <MfaFactorInfo>[],
    this.deletionStatus = AccountDeletionStatus.active,
    this.scheduledDeletionAtUtc,
  });

  /// Immutable account UID.
  final String uid;

  /// Whether this is an anonymous guest session.
  final bool isAnonymous;

  /// Whether the email address is verified.
  final bool emailVerified;

  /// Redacted/masked identifier safe for logs and UI labels.
  final String maskedIdentifier;

  /// Optional display name.
  final String? displayName;

  /// Optional avatar photo URL.
  final String? photoUrl;

  /// Linked authentication providers.
  final List<AuthProviderType> providers;

  /// Enrolled 2FA factors.
  final List<MfaFactorInfo> enrolledFactors;

  /// Optional account deletion status.
  final AccountDeletionStatus deletionStatus;

  /// Optional scheduled deletion timestamp.
  final DateTime? scheduledDeletionAtUtc;

  /// Whether the user has a verified federated identity provider linked.
  bool get hasVerifiedFederatedProvider => providers.any(
        (p) =>
            p == AuthProviderType.google ||
            p == AuthProviderType.facebook ||
            p == AuthProviderType.apple,
      );

  @override
  List<Object?> get props => [
        uid,
        isAnonymous,
        emailVerified,
        maskedIdentifier,
        displayName,
        photoUrl,
        providers,
        enrolledFactors,
        deletionStatus,
        scheduledDeletionAtUtc,
      ];
}

/// Configuration controlling 2FA/MFA factor availability and enforcement.
///
@immutable
class MfaConfig extends Equatable {
  /// Creates an [MfaConfig].
  const MfaConfig({
    this.policy = MfaPolicy.optional,
    this.enableTotpFactor = true,
    this.enableSmsFactor = false,
    this.supportResetUrl,
    this.webRecaptchaVerifierBuilder,
  });

  /// Enforcement policy (`optional` default, `mandatory` opt-in).
  final MfaPolicy policy;

  /// Enables TOTP authenticator app factor (default `true`).
  final bool enableTotpFactor;

  /// Enables SMS OTP factor (default `false` to preserve strict no-CDN CSP).
  final bool enableSmsFactor;

  /// Optional operator/support URL for lost-device 2FA recovery.
  final Uri? supportResetUrl;

  /// Optional Web reCAPTCHA verifier builder for opt-in SMS hosts.
  final Object? Function()? webRecaptchaVerifierBuilder;

  @override
  List<Object?> get props => [
        policy,
        enableTotpFactor,
        enableSmsFactor,
        supportResetUrl,
      ];
}

/// Top-level authentication configuration.
///
@immutable
class AuthConfig extends Equatable {
  /// Creates an [AuthConfig].
  const AuthConfig({
    required this.enabledProviders,
    this.mfa = const MfaConfig(),
    this.webPersistence = WebAuthPersistenceMode.local,
    this.allowAnonymous = false,
  });

  /// Enabled authentication providers.
  final Set<AuthProviderType> enabledProviders;

  /// 2FA/MFA configuration.
  final MfaConfig mfa;

  /// Web persistence policy (`local` for consumer, `none` for admin).
  final WebAuthPersistenceMode webPersistence;

  /// Whether anonymous guest sign-in is enabled.
  final bool allowAnonymous;

  @override
  List<Object?> get props =>
      [enabledProviders, mfa, webPersistence, allowAnonymous];
}

/// Typed authentication failure codes.
///
enum AuthFailureCode {
  /// Invalid email or password.
  invalidCredentials,

  /// Second-factor sign-in challenge required.
  mfaChallengeRequired,

  /// Invalid or expired OTP code.
  invalidOtpCode,

  /// Recent re-authentication required before sensitive MFA changes.
  requiresRecentLogin,

  /// Too many attempts / rate limited.
  rateLimited,

  /// Web SMS reCAPTCHA blocked by CSP or ad-blocker.
  smsRecaptchaBlocked,

  /// Operation cancelled by user.
  cancelled,

  /// Network/provider error.
  networkError,

  /// Unknown/unclassified auth failure.
  unknown,
}

/// Immutable auth failure descriptor.
///
@immutable
class AuthFailure extends Equatable {
  /// Creates an [AuthFailure].
  const AuthFailure({
    required this.code,
    required this.message,
  });

  /// Structured failure code.
  final AuthFailureCode code;

  /// Safe localized or fallback diagnostic message (zero PII/tokens).
  final String message;

  @override
  List<Object?> get props => [code, message];
}
