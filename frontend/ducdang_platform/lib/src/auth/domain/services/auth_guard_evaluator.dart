import 'package:equatable/equatable.dart';
import 'package:meta/meta.dart';

import '../entities/auth_entities.dart';

/// Destination route constants consumed by [AuthGuardEvaluator].
///
@immutable
class AuthGuardRoutes extends Equatable {
  /// Creates an [AuthGuardRoutes].
  const AuthGuardRoutes({
    required this.login,
    required this.emailVerification,
    required this.mfaEnrollment,
    required this.mfaChallenge,
    required this.permanentAccountRequired,
    this.pendingDeletion = '/account/pending-deletion',
  });

  /// Login route path.
  final String login;

  /// Email verification gate path.
  final String emailVerification;

  /// Mandatory 2FA enrollment gate path.
  final String mfaEnrollment;

  /// Pending 2FA sign-in challenge path.
  final String mfaChallenge;

  /// Permanent-account-required gate path.
  final String permanentAccountRequired;

  /// Optional pending-deletion gate path.
  final String pendingDeletion;

  @override
  List<Object?> get props => [
        login,
        emailVerification,
        mfaEnrollment,
        mfaChallenge,
        permanentAccountRequired,
        pendingDeletion,
      ];
}

/// Sealed routing decision produced by [AuthGuardEvaluator].
///
sealed class AuthGuardDecision extends Equatable {
  const AuthGuardDecision();

  @override
  List<Object?> get props => const [];
}

/// Permits navigation to the requested route.
final class AllowAccess extends AuthGuardDecision {
  /// Creates an [AllowAccess] decision.
  const AllowAccess();
}

/// Redirects unauthenticated visitors to login preserving sanitized [returnUri].
final class RedirectToLogin extends AuthGuardDecision {
  /// Creates a [RedirectToLogin] decision.
  const RedirectToLogin(this.returnUri);

  /// Target return URI to restore post-login.
  final String returnUri;

  @override
  List<Object?> get props => [returnUri];
}

/// Redirects unverified permanent users to email verification.
final class RedirectToEmailVerification extends AuthGuardDecision {
  /// Creates a [RedirectToEmailVerification] decision.
  const RedirectToEmailVerification();
}

/// Redirects verified users without factors to 2FA enrollment.
final class RedirectToMfaEnrollment extends AuthGuardDecision {
  /// Creates a [RedirectToMfaEnrollment] decision.
  const RedirectToMfaEnrollment();
}

/// Redirects users with an active second-factor sign-in challenge.
final class RedirectToMfaChallenge extends AuthGuardDecision {
  /// Creates a [RedirectToMfaChallenge] decision.
  const RedirectToMfaChallenge();
}

/// Redirects anonymous users when `mandatory` 2FA requires a permanent account.
final class RedirectToPermanentAccountRequired extends AuthGuardDecision {
  /// Creates a [RedirectToPermanentAccountRequired] decision.
  const RedirectToPermanentAccountRequired();
}

/// Redirects accounts in `pendingDeletion` grace state when enabled.
final class RedirectToPendingDeletionGate extends AuthGuardDecision {
  /// Creates a [RedirectToPendingDeletionGate] decision.
  const RedirectToPendingDeletionGate();
}

/// Deterministic ordered route guard evaluator for auth, 2FA, deletion, and
/// public MoIT legal disclosure routes.
///
/// **Security note (`Constitution VI.10`)**: Mandatory 2FA enforcement in
/// production requires backend JWT second-factor claim verification alongside
/// this client-side guard.
///
class AuthGuardEvaluator {
  /// Creates an [AuthGuardEvaluator].
  const AuthGuardEvaluator({
    required this.mfaPolicy,
    required this.routes,
    this.publicLegalPrefixes = const <String>{'/legal'},
    this.enablePendingDeletionGuard = false,
  });

  /// Active 2FA policy.
  final MfaPolicy mfaPolicy;

  /// Route paths used for guard redirects.
  final AuthGuardRoutes routes;

  /// Route prefixes that bypass auth, 2FA, deletion, and inactivity lock guards.
  final Set<String> publicLegalPrefixes;

  /// Enables Priority 7 pending-deletion redirection when `true`.
  final bool enablePendingDeletionGuard;

  /// Returns `true` when [path] is a publicly accessible MoIT legal route.
  bool isPublicLegalRoute(String path) => publicLegalPrefixes.any(
        (prefix) => path == prefix || path.startsWith('$prefix/'),
      );

  /// Evaluates guard rules in strict priority order. Returns `null` when
  /// the computed target already matches [currentPath] (anti-loop guarantee).
  AuthGuardDecision? evaluate({
    required String currentPath,
    required String currentUri,
    required bool isAuthenticated,
    required bool isVerifyingSession,
    required bool hasPendingMfaChallenge,
    AuthAccount? account,
  }) {
    // Priority 1: public legal routes always allowed.
    if (isPublicLegalRoute(currentPath)) {
      return const AllowAccess();
    }

    // Priority 2: pending MFA challenge takes precedence over standard auth.
    if (hasPendingMfaChallenge) {
      return currentPath == routes.mfaChallenge
          ? null
          : const RedirectToMfaChallenge();
    }

    // Priority 3: unauthenticated visitors redirect to login.
    if (!isAuthenticated && !isVerifyingSession) {
      return currentPath == routes.login ? null : RedirectToLogin(currentUri);
    }

    if (isVerifyingSession || account == null) {
      return const AllowAccess();
    }

    // Priorities 4-6: mandatory 2FA onboarding sequence.
    if (mfaPolicy == MfaPolicy.mandatory) {
      if (account.isAnonymous) {
        return currentPath == routes.permanentAccountRequired
            ? null
            : const RedirectToPermanentAccountRequired();
      }
      if (!account.emailVerified && !account.hasVerifiedFederatedProvider) {
        return currentPath == routes.emailVerification
            ? null
            : const RedirectToEmailVerification();
      }
      if (account.enrolledFactors.isEmpty) {
        return currentPath == routes.mfaEnrollment
            ? null
            : const RedirectToMfaEnrollment();
      }
    }

    // Priority 7: optional pending-deletion grace gate.
    if (enablePendingDeletionGuard &&
        account.deletionStatus == AccountDeletionStatus.pendingDeletion) {
      return currentPath == routes.pendingDeletion
          ? null
          : const RedirectToPendingDeletionGate();
    }

    // Priority 8: allowed.
    return const AllowAccess();
  }
}
