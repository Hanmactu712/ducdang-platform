import 'dart:async';

import 'package:equatable/equatable.dart';
import '../../../core.dart';

import '../domain/notification_entities.dart';

/// State for [UnreadCountCubit].
class UnreadCountState extends Equatable {
  /// Creates an [UnreadCountState].
  const UnreadCountState({
    this.count = 0,
    this.isPollingFallback = false,
  });

  /// Active unread notification count.
  final int count;

  /// `true` while live stream is disconnected and bounded polling is active.
  final bool isPollingFallback;

  @override
  List<Object?> get props => [count, isPollingFallback];
}

/// Manages live unread badge count with automatic bounded polling fallback on
/// disconnect and zero error dialogs.
///
class UnreadCountCubit extends SafeCubit<UnreadCountState> {
  /// Creates an [UnreadCountCubit].
  UnreadCountCubit({
    required NotificationRepository repository,
    required NotificationLiveChannel liveChannel,
    this.pollingInterval = const Duration(seconds: 30),
  })  : _repository = repository,
        _liveChannel = liveChannel,
        super(const UnreadCountState());

  final NotificationRepository _repository;
  final NotificationLiveChannel _liveChannel;

  /// Bounded fallback polling interval when live stream drops.
  final Duration pollingInterval;

  Timer? _pollingTimer;

  /// Loads initial unread count and subscribes to [NotificationLiveChannel].
  Future<void> start() async {
    await refresh();
    trackSubscription(
      _liveChannel.watchEvents().listen(
        (event) {
          if (event.kind == NotificationEventKind.reconnected) {
            _stopPolling();
            safeEmit(UnreadCountState(count: state.count));
            unawaited(refresh());
            return;
          }
          if (event.unreadCountDelta != null) {
            final next =
                (state.count + event.unreadCountDelta!).clamp(0, 999999);
            safeEmit(UnreadCountState(count: next));
          } else if (event.kind == NotificationEventKind.created) {
            safeEmit(UnreadCountState(count: state.count + 1));
          }
        },
        onError: (Object _) => _startPolling(),
        onDone: _startPolling,
      ),
    );
  }

  /// Queries authoritative unread count.
  Future<void> refresh() async {
    final result = await _repository.getUnreadCount();
    result.when(
      ok: (count) => safeEmit(
        UnreadCountState(
          count: count,
          isPollingFallback: state.isPollingFallback,
        ),
      ),
      error: (_) {}, // Keep last known count silently without error dialog.
    );
  }

  void _startPolling() {
    safeEmit(UnreadCountState(count: state.count, isPollingFallback: true));
    _pollingTimer?.cancel();
    _pollingTimer = Timer.periodic(pollingInterval, (_) {
      unawaited(refresh());
    });
    trackTimer(_pollingTimer!);
  }

  void _stopPolling() {
    _pollingTimer?.cancel();
    _pollingTimer = null;
  }

  @override
  Future<void> close() {
    _stopPolling();
    return super.close();
  }
}

/// Manages paginated inbox with optimistic mark-read, delete, and rollback.
///
class NotificationCenterCubit
    extends SafeCubit<AsyncViewState<List<NotificationItem>>> {
  /// Creates a [NotificationCenterCubit].
  NotificationCenterCubit({required NotificationRepository repository})
      : _repository = repository,
        super(const AsyncViewState<List<NotificationItem>>());

  final NotificationRepository _repository;
  String? _cursor;
  bool _hasMore = false;

  /// Whether additional pages remain.
  bool get hasMore => _hasMore;

  /// Loads the first page of notifications.
  Future<void> loadInitial() async {
    safeEmit(
      const AsyncViewState<List<NotificationItem>>(status: AsyncStatus.loading),
    );
    final result = await _repository.getPage();
    result.when(
      ok: (page) {
        _cursor = page.nextCursor;
        _hasMore = page.hasMore;
        safeEmit(
          AsyncViewState<List<NotificationItem>>(
            status:
                page.items.isEmpty ? AsyncStatus.empty : AsyncStatus.success,
            data: page.items,
          ),
        );
      },
      error: (err) => safeEmit(
        AsyncViewState<List<NotificationItem>>(
          status: AsyncStatus.failure,
          errorCode: err.code,
          errorMessage: err.message,
        ),
      ),
    );
  }

  /// Loads the next page if available.
  Future<void> loadMore() async {
    if (!_hasMore) return;
    final current = state.data ?? const <NotificationItem>[];
    final result = await _repository.getPage(cursor: _cursor);
    result.when(
      ok: (page) {
        _cursor = page.nextCursor;
        _hasMore = page.hasMore;
        safeEmit(
          AsyncViewState<List<NotificationItem>>(
            status: AsyncStatus.success,
            data: [...current, ...page.items],
          ),
        );
      },
      error: (_) {}, // Retain existing items cleanly on pagination failure.
    );
  }

  /// Optimistically marks [notificationId] read and rolls back on failure.
  Future<void> markRead(String notificationId) async {
    final previous = state.data ?? const <NotificationItem>[];
    final updated = previous
        .map((i) => i.id == notificationId ? i.copyWith(isRead: true) : i)
        .toList(growable: false);
    safeEmit(
      AsyncViewState<List<NotificationItem>>(
        status: AsyncStatus.success,
        data: updated,
      ),
    );
    final result = await _repository.markRead(notificationId);
    if (result.isError) {
      safeEmit(
        AsyncViewState<List<NotificationItem>>(
          status: AsyncStatus.success,
          data: previous,
          errorCode: result.errorOrNull?.code,
          errorMessage: result.errorOrNull?.message,
        ),
      );
    }
  }

  /// Optimistically deletes [notificationId] and rolls back on failure.
  Future<void> delete(String notificationId) async {
    final previous = state.data ?? const <NotificationItem>[];
    final updated =
        previous.where((i) => i.id != notificationId).toList(growable: false);
    safeEmit(
      AsyncViewState<List<NotificationItem>>(
        status: updated.isEmpty ? AsyncStatus.empty : AsyncStatus.success,
        data: updated,
      ),
    );
    final result = await _repository.deleteNotification(notificationId);
    if (result.isError) {
      safeEmit(
        AsyncViewState<List<NotificationItem>>(
          status: AsyncStatus.success,
          data: previous,
          errorCode: result.errorOrNull?.code,
          errorMessage: result.errorOrNull?.message,
        ),
      );
    }
  }
}

/// Manages notification preferences locking mandatory categories ON.
///
class NotificationPreferencesCubit
    extends SafeCubit<AsyncViewState<List<NotificationPreference>>> {
  /// Creates a [NotificationPreferencesCubit].
  NotificationPreferencesCubit({required NotificationRepository repository})
      : _repository = repository,
        super(const AsyncViewState<List<NotificationPreference>>());

  final NotificationRepository _repository;

  /// Loads preferences.
  Future<void> load() async {
    safeEmit(
      const AsyncViewState<List<NotificationPreference>>(
        status: AsyncStatus.loading,
      ),
    );
    final result = await _repository.getPreferences();
    result.when(
      ok: (prefs) => safeEmit(
        AsyncViewState<List<NotificationPreference>>(
          status: prefs.isEmpty ? AsyncStatus.empty : AsyncStatus.success,
          data: prefs,
        ),
      ),
      error: (err) => safeEmit(
        AsyncViewState<List<NotificationPreference>>(
          status: AsyncStatus.failure,
          errorCode: err.code,
          errorMessage: err.message,
        ),
      ),
    );
  }

  /// Toggles [preference], refusing to disable mandatory categories.
  Future<void> toggle(
    NotificationPreference preference, {
    required bool enabled,
  }) async {
    if (preference.isMandatory && !enabled) return;
    final previous = state.data ?? const <NotificationPreference>[];
    final desired = preference.copyWith(isEnabled: enabled);
    final result = await _repository.updatePreference(desired);
    result.when(
      ok: (saved) => safeEmit(
        AsyncViewState<List<NotificationPreference>>(
          status: AsyncStatus.success,
          data: previous
              .map(
                (p) => p.categoryKey == saved.categoryKey &&
                        p.channelKey == saved.channelKey
                    ? saved
                    : p,
              )
              .toList(growable: false),
        ),
      ),
      error: (err) => safeEmit(
        AsyncViewState<List<NotificationPreference>>(
          status: AsyncStatus.failure,
          data: previous,
          errorCode: err.code,
          errorMessage: err.message,
        ),
      ),
    );
  }
}

/// Manages connected push devices list with optimistic removal rollback.
///
class ConnectedDevicesCubit
    extends SafeCubit<AsyncViewState<List<ConnectedPushDevice>>> {
  /// Creates a [ConnectedDevicesCubit].
  ConnectedDevicesCubit({required NotificationRepository repository})
      : _repository = repository,
        super(const AsyncViewState<List<ConnectedPushDevice>>());

  final NotificationRepository _repository;

  /// Loads registered devices.
  Future<void> load() async {
    safeEmit(
      const AsyncViewState<List<ConnectedPushDevice>>(
        status: AsyncStatus.loading,
      ),
    );
    final result = await _repository.getDevices();
    result.when(
      ok: (devices) => safeEmit(
        AsyncViewState<List<ConnectedPushDevice>>(
          status: devices.isEmpty ? AsyncStatus.empty : AsyncStatus.success,
          data: devices,
        ),
      ),
      error: (err) => safeEmit(
        AsyncViewState<List<ConnectedPushDevice>>(
          status: AsyncStatus.failure,
          errorCode: err.code,
          errorMessage: err.message,
        ),
      ),
    );
  }

  /// Removes [deviceId] optimistically and rolls back on failure.
  Future<void> removeDevice(String deviceId) async {
    final previous = state.data ?? const <ConnectedPushDevice>[];
    final next =
        previous.where((d) => d.deviceId != deviceId).toList(growable: false);
    safeEmit(
      AsyncViewState<List<ConnectedPushDevice>>(
        status: next.isEmpty ? AsyncStatus.empty : AsyncStatus.success,
        data: next,
      ),
    );
    final result = await _repository.removeDevice(deviceId);
    if (result.isError) {
      safeEmit(
        AsyncViewState<List<ConnectedPushDevice>>(
          status: AsyncStatus.success,
          data: previous,
          errorCode: result.errorOrNull?.code,
          errorMessage: result.errorOrNull?.message,
        ),
      );
    }
  }
}

/// Handles push permission, token registration, foreground presentation, and
/// deferred deep-link capture for unauthenticated taps.
///
class PushRegistrationCubit extends SafeCubit<String?> {
  /// Creates a [PushRegistrationCubit].
  PushRegistrationCubit({
    required PushTokenSource tokenSource,
    required NotificationRepository repository,
    required NotificationRouteMapper routeMapper,
    DeferredDeepLinkStore? deferredDeepLinkStore,
    ForegroundNotificationPresenter? foregroundPresenter,
    this.webVapidKey,
  })  : _tokenSource = tokenSource,
        _repository = repository,
        _routeMapper = routeMapper,
        _deferredDeepLinkStore = deferredDeepLinkStore,
        _foregroundPresenter = foregroundPresenter,
        super(null);

  final PushTokenSource _tokenSource;
  final NotificationRepository _repository;
  final NotificationRouteMapper _routeMapper;
  final DeferredDeepLinkStore? _deferredDeepLinkStore;
  final ForegroundNotificationPresenter? _foregroundPresenter;

  /// Optional Web Push VAPID public key.
  final String? webVapidKey;

  /// Requests permission and registers token gracefully (no-op if unsupported/denied).
  Future<void> initialize() async {
    try {
      final granted = await _tokenSource.requestPermission();
      if (!granted) return;
      final token = await _tokenSource.getToken(webVapidKey: webVapidKey);
      if (token != null && token.isNotEmpty) {
        await _repository.registerDeviceToken(token);
        safeEmit(token);
      }
      trackSubscription(
        _tokenSource.onForegroundMessage.listen((payload) {
          unawaited(_foregroundPresenter?.presentForeground(payload));
        }),
      );
    } on Object {
      // Unsupported browser or denied permission degrades gracefully to in-app inbox.
    }
  }

  /// Resolves a notification tap, storing the route in [DeferredDeepLinkStore]
  /// when unauthenticated.
  String? handleTap(
    RemoteNotificationPayload payload, {
    required bool isAuthenticated,
  }) {
    final route = _routeMapper.resolveRoute(
      payload.routeKey,
      payload.routeParams,
    );
    if (route == null) return null;
    if (!isAuthenticated) {
      _deferredDeepLinkStore?.setPendingRoute(route);
      return null;
    }
    return route;
  }
}
