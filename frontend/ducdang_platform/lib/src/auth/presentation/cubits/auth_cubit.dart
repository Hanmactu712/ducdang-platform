import 'package:equatable/equatable.dart';
import '../../../../core.dart';

import '../../domain/entities/auth_entities.dart';
import '../../domain/repositories/auth_repository.dart';

/// Authentication session status.
enum AuthStatus {
  /// Session state not yet determined.
  unknown,

  /// Initial auth verification in progress.
  verifying,

  /// User is unauthenticated.
  unauthenticated,

  /// Second-factor challenge required before completing sign-in.
  mfaChallengeRequired,

  /// User is authenticated.
  authenticated,
}

/// Immutable state emitted by [AuthCubit].
///
class AuthState extends Equatable {
  /// Creates an [AuthState].
  const AuthState({
    this.status = AuthStatus.unknown,
    this.account,
    this.isBusy = false,
    this.failure,
    this.restoredRoute,
  });

  /// Current session status.
  final AuthStatus status;

  /// Active authenticated account projection, if signed in.
  final AuthAccount? account;

  /// Whether an auth mutation is currently in progress.
  final bool isBusy;

  /// Most recent auth failure, if any.
  final AuthFailure? failure;

  /// Sanitized deferred deep-link route consumed after sign-in.
  final String? restoredRoute;

  /// Returns a copy with selectively updated fields.
  AuthState copyWith({
    AuthStatus? status,
    AuthAccount? account,
    bool clearAccount = false,
    bool? isBusy,
    AuthFailure? failure,
    bool clearFailure = false,
    String? restoredRoute,
    bool clearRestoredRoute = false,
  }) =>
      AuthState(
        status: status ?? this.status,
        account: clearAccount ? null : (account ?? this.account),
        isBusy: isBusy ?? this.isBusy,
        failure: clearFailure ? null : (failure ?? this.failure),
        restoredRoute:
            clearRestoredRoute ? null : (restoredRoute ?? this.restoredRoute),
      );

  @override
  List<Object?> get props => [status, account, isBusy, failure, restoredRoute];
}

/// Cubit managing authentication, linking, password reset, sync hooks, and
/// deferred deep-link restoration.
///
class AuthCubit extends SafeCubit<AuthState> {
  /// Creates an [AuthCubit].
  AuthCubit({
    required AuthRepository repository,
    AuthSyncHook? syncHook,
    SessionLifecycleNotifier? lifecycleNotifier,
    DeferredDeepLinkStore? deferredDeepLinkStore,
  })  : _repository = repository,
        _syncHook = syncHook,
        _lifecycleNotifier = lifecycleNotifier,
        _deferredDeepLinkStore = deferredDeepLinkStore,
        super(const AuthState()) {
    trackSubscription(
      _repository.watchAuthStateChanges().listen(_onAuthChanged),
    );
  }

  final AuthRepository _repository;
  final AuthSyncHook? _syncHook;
  final SessionLifecycleNotifier? _lifecycleNotifier;
  final DeferredDeepLinkStore? _deferredDeepLinkStore;

  void _onAuthChanged(AuthAccount? account) {
    if (account == null) {
      if (state.status == AuthStatus.authenticated) {
        _lifecycleNotifier?.notifyTeardown('external_sign_out');
      }
      safeEmit(
        state.copyWith(
          status: AuthStatus.unauthenticated,
          clearAccount: true,
          isBusy: false,
        ),
      );
      return;
    }
    safeEmit(
      state.copyWith(
        status: AuthStatus.authenticated,
        account: account,
        isBusy: false,
        clearFailure: true,
      ),
    );
  }

  /// Signs in with email and password.
  Future<void> signInWithEmail(String email, String password) async {
    await _runAuthAction(() => _repository.signInWithEmail(email, password));
  }

  /// Registers a permanent account with email and password.
  Future<void> signUpWithEmail(String email, String password) async {
    await _runAuthAction(() => _repository.signUpWithEmail(email, password));
  }

  /// Signs in with a federated provider (Google, Facebook, built-in Apple).
  Future<void> signInWithProvider(AuthProviderType provider) async {
    await _runAuthAction(() => _repository.signInWithProvider(provider));
  }

  /// Starts an anonymous guest session.
  Future<void> signInAnonymously() async {
    await _runAuthAction(_repository.signInAnonymously);
  }

  /// Links a permanent provider onto the active anonymous account.
  Future<void> linkWithProvider(AuthProviderType provider) async {
    await _runAuthAction(() => _repository.linkWithProvider(provider));
  }

  /// Sends a password reset email.
  Future<Result<void, AuthFailure>> sendPasswordResetEmail(String email) =>
      _repository.sendPasswordResetEmail(email);

  /// Sends an email verification link.
  Future<Result<void, AuthFailure>> sendEmailVerification() =>
      _repository.sendEmailVerification();

  /// Signs out cleanly running [AuthSyncHook.onBeforeSignOut] first.
  Future<void> signOut() async {
    await _syncHook?.onBeforeSignOut();
    _lifecycleNotifier?.notifyTeardown('sign_out');
    await _repository.signOut();
    safeEmit(
      const AuthState(status: AuthStatus.unauthenticated),
    );
  }

  Future<void> _runAuthAction(
    Future<Result<AuthAccount, AuthFailure>> Function() action,
  ) async {
    safeEmit(state.copyWith(isBusy: true, clearFailure: true));
    final result = await action();
    await result.when(
      ok: (account) async {
        final hook = _syncHook;
        if (hook != null) {
          final synced = await hook.onSignedIn(account);
          synced.when(
            ok: (finalAccount) {
              final pending = _deferredDeepLinkStore?.consumePendingRoute();
              safeEmit(
                AuthState(
                  status: AuthStatus.authenticated,
                  account: finalAccount,
                  restoredRoute: pending,
                ),
              );
            },
            error: (failure) {
              safeEmit(
                state.copyWith(
                  isBusy: false,
                  failure: failure,
                ),
              );
            },
          );
          return;
        }
        final pending = _deferredDeepLinkStore?.consumePendingRoute();
        safeEmit(
          AuthState(
            status: AuthStatus.authenticated,
            account: account,
            restoredRoute: pending,
          ),
        );
      },
      error: (failure) async {
        if (failure.code == AuthFailureCode.mfaChallengeRequired) {
          safeEmit(
            state.copyWith(
              status: AuthStatus.mfaChallengeRequired,
              isBusy: false,
              failure: failure,
            ),
          );
          return;
        }
        safeEmit(state.copyWith(isBusy: false, failure: failure));
      },
    );
  }
}
