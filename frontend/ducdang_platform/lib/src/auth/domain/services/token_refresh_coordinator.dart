import 'dart:async';

import '../../../../core.dart';

/// Fetches fresh token metadata from the active auth SDK.
typedef TokenMetadataFetcher = Future<TokenMetadata?> Function({
  required bool forceRefresh,
});

/// Single-flight reactive & proactive token refresh coordinator with
/// cross-tab external sign-out / revocation teardown protection.
///
class TokenRefreshCoordinator implements TokenRefresher {
  /// Creates a [TokenRefreshCoordinator].
  TokenRefreshCoordinator({
    required TokenMetadataFetcher fetcher,
    this.preExpiryBuffer = const Duration(minutes: 5),
    ClockProvider clock = defaultSystemClock,
    SecureStorageVault? vault,
    SessionLifecycleNotifier? lifecycleNotifier,
    Future<void> Function()? onExternalSignOutOrRevocation,
  })  : _fetcher = fetcher,
        _clock = clock,
        _vault = vault,
        _lifecycleNotifier = lifecycleNotifier,
        _onExternalSignOutOrRevocation = onExternalSignOutOrRevocation;

  final TokenMetadataFetcher _fetcher;
  final ClockProvider _clock;
  final SecureStorageVault? _vault;
  final SessionLifecycleNotifier? _lifecycleNotifier;
  final Future<void> Function()? _onExternalSignOutOrRevocation;

  /// Time before expiry when proactive background refresh triggers.
  final Duration preExpiryBuffer;

  TokenMetadata? _cached;
  Future<String?>? _inFlight;
  Timer? _refreshTimer;
  int _sessionEpoch = 0;

  @override
  Future<String?> getFreshToken({bool forceRefresh = false}) {
    final cached = _cached;
    if (!forceRefresh &&
        cached != null &&
        cached.expirationTime.isAfter(_clock().add(preExpiryBuffer))) {
      return Future<String?>.value(cached.token);
    }

    final existing = _inFlight;
    if (existing != null) {
      return existing;
    }

    final epochAtStart = _sessionEpoch;
    final future = _performFetch(
      forceRefresh: forceRefresh,
      epochAtStart: epochAtStart,
    );
    _inFlight = future;
    future.whenComplete(() {
      if (identical(_inFlight, future)) {
        _inFlight = null;
      }
    });
    return future;
  }

  Future<String?> _performFetch({
    required bool forceRefresh,
    required int epochAtStart,
  }) async {
    final metadata = await _fetcher(forceRefresh: forceRefresh);
    // Drop stale result if sign-out or cross-tab revocation raced this fetch.
    if (epochAtStart != _sessionEpoch || metadata == null) {
      return null;
    }
    _cached = metadata;
    _scheduleProactiveRefresh(metadata.expirationTime);
    return metadata.token;
  }

  void _scheduleProactiveRefresh(DateTime expirationTime) {
    _refreshTimer?.cancel();
    final delay = expirationTime.subtract(preExpiryBuffer).difference(_clock());
    if (delay <= Duration.zero) return;
    _refreshTimer = Timer(delay, () {
      unawaited(getFreshToken(forceRefresh: true));
    });
  }

  /// Reschedules the proactive refresh timer after app resume from background.
  void onAppResumed() {
    final cached = _cached;
    if (cached == null) return;
    final remaining = cached.expirationTime.difference(_clock());
    if (remaining <= preExpiryBuffer) {
      unawaited(getFreshToken(forceRefresh: true));
    } else {
      _scheduleProactiveRefresh(cached.expirationTime);
    }
  }

  /// Cancels timers, invalidates any racing refresh, wipes vault, notifies
  /// lifecycle listeners, and invokes the external sign-out callback.
  Future<void> handleExternalSignOutOrRevocation() async {
    _sessionEpoch++;
    _refreshTimer?.cancel();
    _refreshTimer = null;
    _cached = null;
    await _vault?.deleteAll();
    _lifecycleNotifier?.notifyTeardown('external_revocation');
    await _onExternalSignOutOrRevocation?.call();
  }

  @override
  Future<void> clearTokenCache() async {
    _sessionEpoch++;
    _refreshTimer?.cancel();
    _refreshTimer = null;
    _cached = null;
    await _vault?.deleteAll();
  }

  /// Cancels active proactive timers.
  void dispose() {
    _refreshTimer?.cancel();
    _refreshTimer = null;
  }
}
