import 'dart:async';

import 'cancellable_operation_token.dart';

/// Tracks subscriptions, timers, and cancellable tokens for deterministic disposal.
///
mixin ManagedResourceMixin {
  final List<StreamSubscription<dynamic>> _subscriptions =
      <StreamSubscription<dynamic>>[];
  final List<Timer> _timers = <Timer>[];
  final List<CancellableOperationToken> _tokens = <CancellableOperationToken>[];
  final List<FutureOr<void> Function()> _disposers =
      <FutureOr<void> Function()>[];

  /// Registers [subscription] to be cancelled when [releaseManagedResources] runs.
  void trackSubscription(StreamSubscription<dynamic> subscription) {
    _subscriptions.add(subscription);
  }

  /// Registers [timer] to be cancelled when [releaseManagedResources] runs.
  void trackTimer(Timer timer) {
    _timers.add(timer);
  }

  /// Registers [token] to be cancelled when [releaseManagedResources] runs.
  void trackToken(CancellableOperationToken token) {
    _tokens.add(token);
  }

  /// Registers an arbitrary [disposer] callback.
  void addDisposer(FutureOr<void> Function() disposer) {
    _disposers.add(disposer);
  }

  /// Creates and tracks a [CancellableOperationToken] for [action], cancelling it
  /// automatically when resources are released.
  Future<void> runGuarded(
    Future<void> Function(CancellableOperationToken token) action,
  ) async {
    final token = CancellableOperationToken();
    _tokens.add(token);
    try {
      await action(token);
    } finally {
      _tokens.remove(token);
    }
  }

  /// Cancels all tracked tokens, timers, subscriptions, and disposers.
  Future<void> releaseManagedResources() async {
    for (final token in List<CancellableOperationToken>.of(_tokens)) {
      token.cancel();
    }
    _tokens.clear();

    for (final timer in List<Timer>.of(_timers)) {
      timer.cancel();
    }
    _timers.clear();

    final subs = List<StreamSubscription<dynamic>>.of(_subscriptions);
    _subscriptions.clear();
    for (final sub in subs) {
      await sub.cancel();
    }

    final disposers = List<FutureOr<void> Function()>.of(_disposers);
    _disposers.clear();
    for (final disposer in disposers) {
      await disposer();
    }
  }
}
