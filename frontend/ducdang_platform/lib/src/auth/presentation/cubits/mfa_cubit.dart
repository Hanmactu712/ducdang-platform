import 'package:equatable/equatable.dart';
import '../../../../core.dart';

import '../../domain/entities/auth_entities.dart';
import '../../domain/repositories/auth_repository.dart';

/// Immutable state emitted by [MfaCubit].
///
class MfaState extends Equatable {
  /// Creates an [MfaState].
  const MfaState({
    this.isLoading = false,
    this.enrolledFactors = const <MfaFactorInfo>[],
    this.totpSetup,
    this.pendingVerificationId,
    this.failure,
    this.reauthRequired = false,
    this.challengeResolvedAccount,
  });

  /// Whether an MFA operation is in progress.
  final bool isLoading;

  /// Enrolled factors for the active account.
  final List<MfaFactorInfo> enrolledFactors;

  /// Active TOTP enrollment setup payload, if started.
  final TotpEnrollmentSetup? totpSetup;

  /// Active SMS verification ID for enrollment or sign-in challenge.
  final String? pendingVerificationId;

  /// Most recent MFA failure, if any.
  final AuthFailure? failure;

  /// Whether the host UI must prompt recent re-authentication.
  final bool reauthRequired;

  /// Account returned once a sign-in MFA challenge succeeds.
  final AuthAccount? challengeResolvedAccount;

  /// Returns a copy with selectively updated fields.
  MfaState copyWith({
    bool? isLoading,
    List<MfaFactorInfo>? enrolledFactors,
    TotpEnrollmentSetup? totpSetup,
    bool clearTotpSetup = false,
    String? pendingVerificationId,
    bool clearVerificationId = false,
    AuthFailure? failure,
    bool clearFailure = false,
    bool? reauthRequired,
    AuthAccount? challengeResolvedAccount,
  }) =>
      MfaState(
        isLoading: isLoading ?? this.isLoading,
        enrolledFactors: enrolledFactors ?? this.enrolledFactors,
        totpSetup: clearTotpSetup ? null : (totpSetup ?? this.totpSetup),
        pendingVerificationId: clearVerificationId
            ? null
            : (pendingVerificationId ?? this.pendingVerificationId),
        failure: clearFailure ? null : (failure ?? this.failure),
        reauthRequired: reauthRequired ?? this.reauthRequired,
        challengeResolvedAccount:
            challengeResolvedAccount ?? this.challengeResolvedAccount,
      );

  @override
  List<Object?> get props => [
        isLoading,
        enrolledFactors,
        totpSetup,
        pendingVerificationId,
        failure,
        reauthRequired,
        challengeResolvedAccount,
      ];
}

/// Cubit coordinating TOTP/SMS 2FA enrollment, factor listing, unenrollment,
/// and two-step SMS / TOTP sign-in challenges.
///
class MfaCubit extends SafeCubit<MfaState> {
  /// Creates an [MfaCubit].
  MfaCubit({required AuthRepository repository})
      : _repository = repository,
        super(const MfaState());

  final AuthRepository _repository;

  /// Loads currently enrolled 2FA factors.
  Future<void> loadFactors() async {
    safeEmit(state.copyWith(isLoading: true, clearFailure: true));
    final result = await _repository.listEnrolledFactors();
    result.when(
      ok: (factors) => safeEmit(
        state.copyWith(isLoading: false, enrolledFactors: factors),
      ),
      error: (failure) => safeEmit(
        state.copyWith(isLoading: false, failure: failure),
      ),
    );
  }

  /// Starts TOTP authenticator enrollment (requires recent re-authentication).
  Future<void> startTotpEnrollment() async {
    safeEmit(
      state.copyWith(
        isLoading: true,
        clearFailure: true,
        reauthRequired: false,
      ),
    );
    final result = await _repository.startTotpEnrollment();
    result.when(
      ok: (setup) => safeEmit(
        state.copyWith(isLoading: false, totpSetup: setup),
      ),
      error: (failure) => safeEmit(
        state.copyWith(
          isLoading: false,
          failure: failure,
          reauthRequired: failure.code == AuthFailureCode.requiresRecentLogin,
        ),
      ),
    );
  }

  /// Confirms TOTP enrollment with a 6-digit authenticator code.
  Future<void> confirmTotpEnrollment(String code) async {
    final setup = state.totpSetup;
    if (setup == null) return;
    safeEmit(state.copyWith(isLoading: true, clearFailure: true));
    final result = await _repository.confirmTotpEnrollment(setup, code);
    result.when(
      ok: (factor) => safeEmit(
        state.copyWith(
          isLoading: false,
          clearTotpSetup: true,
          enrolledFactors: [...state.enrolledFactors, factor],
        ),
      ),
      error: (failure) => safeEmit(
        state.copyWith(isLoading: false, failure: failure),
      ),
    );
  }

  /// Triggers an SMS OTP sign-in challenge for [factorUid].
  Future<void> startSmsChallenge(String factorUid) async {
    safeEmit(state.copyWith(isLoading: true, clearFailure: true));
    final result = await _repository.startSmsMfaChallenge(factorUid);
    result.when(
      ok: (verificationId) => safeEmit(
        state.copyWith(
          isLoading: false,
          pendingVerificationId: verificationId,
        ),
      ),
      error: (failure) => safeEmit(
        state.copyWith(isLoading: false, failure: failure),
      ),
    );
  }

  /// Resolves a TOTP or SMS sign-in challenge.
  Future<void> resolveChallenge({
    required String factorUid,
    required String code,
  }) async {
    safeEmit(state.copyWith(isLoading: true, clearFailure: true));
    final result = await _repository.resolveMfaChallenge(
      factorUid: factorUid,
      code: code,
      verificationId: state.pendingVerificationId,
    );
    result.when(
      ok: (account) => safeEmit(
        state.copyWith(
          isLoading: false,
          clearVerificationId: true,
          challengeResolvedAccount: account,
        ),
      ),
      error: (failure) => safeEmit(
        state.copyWith(isLoading: false, failure: failure),
      ),
    );
  }

  /// Unenrolls [factorUid] (enforces recent re-authentication).
  Future<void> unenrollFactor(String factorUid) async {
    safeEmit(
      state.copyWith(
        isLoading: true,
        clearFailure: true,
        reauthRequired: false,
      ),
    );
    final result = await _repository.unenrollFactor(factorUid);
    result.when(
      ok: (_) => safeEmit(
        state.copyWith(
          isLoading: false,
          enrolledFactors: state.enrolledFactors
              .where((f) => f.uid != factorUid)
              .toList(growable: false),
        ),
      ),
      error: (failure) => safeEmit(
        state.copyWith(
          isLoading: false,
          failure: failure,
          reauthRequired: failure.code == AuthFailureCode.requiresRecentLogin,
        ),
      ),
    );
  }
}
