import 'dart:async';

import '../utils/clock_provider.dart';

/// Broadcasts explicit session teardown events (sign-out, cross-tab revocation).
///
class SessionLifecycleNotifier {
  final StreamController<String> _teardownController =
      StreamController<String>.broadcast();

  /// Stream of teardown reason codes (`sign_out`, `external_revocation`, etc.).
  Stream<String> get onTeardown => _teardownController.stream;

  /// Emits a session teardown notification with [reason].
  void notifyTeardown(String reason) {
    if (!_teardownController.isClosed) {
      _teardownController.add(reason);
    }
  }

  /// Disposes the underlying stream controller.
  Future<void> dispose() => _teardownController.close();
}

/// Tracks the last write-mutation timestamp so read-after-write queries can
/// coordinate brief eventual-consistency waits.
///
class SyncFreshnessStore {
  /// Creates a [SyncFreshnessStore].
  SyncFreshnessStore({ClockProvider clock = defaultSystemClock})
      : _clock = clock;

  final ClockProvider _clock;
  DateTime? _lastMutationUtc;

  /// UTC timestamp of the most recent recorded mutation, if any.
  DateTime? get lastMutationUtc => _lastMutationUtc;

  /// Marks that a write mutation completed at the current clock timestamp.
  void recordMutation() {
    _lastMutationUtc = _clock();
  }

  /// Waits briefly if a mutation completed within [window] ago.
  Future<void> waitIfStale(Duration window) async {
    final last = _lastMutationUtc;
    if (last == null) return;
    final elapsed = _clock().difference(last);
    final remaining = window - elapsed;
    if (remaining > Duration.zero) {
      await Future<void>.delayed(remaining);
    }
  }

  /// Clears stored mutation timestamps.
  void clear() {
    _lastMutationUtc = null;
  }
}
