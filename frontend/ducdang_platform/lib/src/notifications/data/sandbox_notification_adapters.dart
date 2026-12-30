import 'dart:async';

import 'package:flutter/foundation.dart' show kIsWeb;
import '../../../core.dart';

import '../domain/notification_entities.dart';

/// Default [ForegroundNotificationPresenter] delegating to [LocalNotificationService]
/// on mobile and invoking [onWebBanner] on Web.
///
class DefaultForegroundNotificationPresenter
    implements ForegroundNotificationPresenter {
  /// Creates a [DefaultForegroundNotificationPresenter].
  const DefaultForegroundNotificationPresenter({
    this.localNotifications,
    this.onWebBanner,
    this.isWebOverride,
  });

  /// Mobile local notification service.
  final LocalNotificationService? localNotifications;

  /// Optional Web in-app banner/toast callback.
  final void Function(RemoteNotificationPayload payload)? onWebBanner;

  /// Optional platform override for deterministic unit tests.
  final bool? isWebOverride;

  @override
  Future<void> presentForeground(RemoteNotificationPayload payload) async {
    final isWeb = isWebOverride ?? kIsWeb;
    if (isWeb) {
      onWebBanner?.call(payload);
      return;
    }
    await localNotifications?.show(
      id: payload.id,
      title: payload.title,
      body: payload.body,
      payload: payload.routeKey,
    );
  }
}

/// Deterministic in-memory [NotificationLiveChannel] for sample app and tests.
class SandboxNotificationLiveChannel implements NotificationLiveChannel {
  final StreamController<NotificationEvent> _controller =
      StreamController<NotificationEvent>.broadcast();

  /// Emits a synthetic [event].
  void emitEvent(NotificationEvent event) {
    if (!_controller.isClosed) _controller.add(event);
  }

  /// Emits a synthetic error to test polling fallback.
  void emitError(Object error) {
    if (!_controller.isClosed) _controller.addError(error);
  }

  @override
  Stream<NotificationEvent> watchEvents() => _controller.stream;

  @override
  Future<void> reconnect() async {
    emitEvent(const NotificationEvent(kind: NotificationEventKind.reconnected));
  }

  /// Disposes stream resources.
  Future<void> dispose() => _controller.close();
}

/// Deterministic in-memory [NotificationRepository] for sample app and tests.
class SandboxNotificationRepository implements NotificationRepository {
  final List<NotificationItem> _items = <NotificationItem>[
    NotificationItem(
      id: 'n1',
      title: 'Welcome',
      body: 'Your sandbox workspace is ready.',
      categoryKey: 'system',
      isRead: false,
      createdAtUtc: DateTime.utc(2026, 12, 27),
      routeKey: 'home',
    ),
  ];

  final List<NotificationPreference> _prefs = <NotificationPreference>[
    const NotificationPreference(
      categoryKey: 'security',
      channelKey: NotificationChannelKey.inApp,
      isEnabled: true,
      isMandatory: true,
    ),
    const NotificationPreference(
      categoryKey: 'marketing',
      channelKey: NotificationChannelKey.push,
      isEnabled: false,
    ),
  ];

  final List<ConnectedPushDevice> _devices = <ConnectedPushDevice>[
    ConnectedPushDevice(
      deviceId: 'dev-1',
      platform: 'web',
      displayLabel: 'Chrome Desktop',
      lastActiveAtUtc: DateTime.utc(2026, 12, 27),
    ),
  ];

  @override
  Future<Result<int, NotificationFailure>> getUnreadCount() async =>
      Result.ok(_items.where((i) => !i.isRead).length);

  @override
  Future<Result<NotificationPage, NotificationFailure>> getPage({
    String? cursor,
    int pageSize = 20,
  }) async =>
      Result.ok(
        NotificationPage(
          items: List<NotificationItem>.unmodifiable(_items),
          hasMore: false,
        ),
      );

  @override
  Future<Result<void, NotificationFailure>> markRead(
    String notificationId,
  ) async {
    for (var i = 0; i < _items.length; i++) {
      if (_items[i].id == notificationId) {
        _items[i] = _items[i].copyWith(isRead: true);
      }
    }
    return const Result.ok(null);
  }

  @override
  Future<Result<void, NotificationFailure>> markAllRead() async {
    for (var i = 0; i < _items.length; i++) {
      _items[i] = _items[i].copyWith(isRead: true);
    }
    return const Result.ok(null);
  }

  @override
  Future<Result<void, NotificationFailure>> deleteNotification(
    String notificationId,
  ) async {
    _items.removeWhere((i) => i.id == notificationId);
    return const Result.ok(null);
  }

  @override
  Future<Result<void, NotificationFailure>> clearAll() async {
    _items.clear();
    return const Result.ok(null);
  }

  @override
  Future<Result<List<NotificationPreference>, NotificationFailure>>
      getPreferences() async =>
          Result.ok(List<NotificationPreference>.unmodifiable(_prefs));

  @override
  Future<Result<NotificationPreference, NotificationFailure>> updatePreference(
    NotificationPreference preference,
  ) async {
    final idx = _prefs.indexWhere(
      (p) =>
          p.categoryKey == preference.categoryKey &&
          p.channelKey == preference.channelKey,
    );
    if (idx >= 0) {
      if (_prefs[idx].isMandatory && !preference.isEnabled) {
        return const Result.error(
          NotificationFailure(
            code: 'MANDATORY_CATEGORY',
            message: 'Mandatory notifications cannot be disabled.',
          ),
        );
      }
      _prefs[idx] = preference;
    }
    return Result.ok(preference);
  }

  @override
  Future<Result<List<ConnectedPushDevice>, NotificationFailure>>
      getDevices() async =>
          Result.ok(List<ConnectedPushDevice>.unmodifiable(_devices));

  @override
  Future<Result<void, NotificationFailure>> registerDeviceToken(
    String token,
  ) async =>
      const Result.ok(null);

  @override
  Future<Result<void, NotificationFailure>> removeDevice(
    String deviceId,
  ) async {
    _devices.removeWhere((d) => d.deviceId == deviceId);
    return const Result.ok(null);
  }
}
