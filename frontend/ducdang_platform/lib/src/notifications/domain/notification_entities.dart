import 'package:equatable/equatable.dart';
import 'package:meta/meta.dart';
import '../../../core.dart';

/// Live notification stream event kinds.
///
enum NotificationEventKind {
  /// New notification created.
  created,

  /// Read status changed.
  readChanged,

  /// Notification deleted.
  deleted,

  /// Live channel reconnected after disconnect.
  reconnected,
}

/// Supported notification delivery channels.
enum NotificationChannelKey {
  /// In-app notification inbox.
  inApp,

  /// Mobile / Web push notification.
  push,

  /// Email delivery channel.
  email,
}

/// Immutable notification inbox record.
///
@immutable
class NotificationItem extends Equatable {
  /// Creates a [NotificationItem].
  const NotificationItem({
    required this.id,
    required this.title,
    required this.body,
    required this.categoryKey,
    required this.isRead,
    required this.createdAtUtc,
    this.routeKey,
    this.routeParams = const <String, String>{},
  });

  /// Unique notification ID.
  final String id;

  /// Title text.
  final String title;

  /// Body text.
  final String body;

  /// Category identifier.
  final String categoryKey;

  /// Read state flag.
  final bool isRead;

  /// UTC creation timestamp.
  final DateTime createdAtUtc;

  /// Optional deep-link route key mapped via [NotificationRouteMapper].
  final String? routeKey;

  /// Optional route parameters.
  final Map<String, String> routeParams;

  /// Returns a copy with updated read flag.
  NotificationItem copyWith({bool? isRead}) => NotificationItem(
        id: id,
        title: title,
        body: body,
        categoryKey: categoryKey,
        isRead: isRead ?? this.isRead,
        createdAtUtc: createdAtUtc,
        routeKey: routeKey,
        routeParams: routeParams,
      );

  @override
  List<Object?> get props => [
        id,
        title,
        body,
        categoryKey,
        isRead,
        createdAtUtc,
        routeKey,
        routeParams,
      ];
}

/// Event delivered over transport-agnostic [NotificationLiveChannel].
///
@immutable
class NotificationEvent extends Equatable {
  /// Creates a [NotificationEvent].
  const NotificationEvent({
    required this.kind,
    this.item,
    this.notificationId,
    this.unreadCountDelta,
  });

  /// Event kind.
  final NotificationEventKind kind;

  /// Associated item (e.g. for [NotificationEventKind.created]).
  final NotificationItem? item;

  /// Target notification ID.
  final String? notificationId;

  /// Optional unread count delta.
  final int? unreadCountDelta;

  @override
  List<Object?> get props => [kind, item, notificationId, unreadCountDelta];
}

/// Paginated notification inbox page.
@immutable
class NotificationPage extends Equatable {
  /// Creates a [NotificationPage].
  const NotificationPage({
    required this.items,
    required this.hasMore,
    this.nextCursor,
  });

  /// Items in this page.
  final List<NotificationItem> items;

  /// Whether more items exist.
  final bool hasMore;

  /// Optional opaque pagination cursor.
  final String? nextCursor;

  @override
  List<Object?> get props => [items, hasMore, nextCursor];
}

/// User preference for a `(categoryKey, channelKey)` pair.
@immutable
class NotificationPreference extends Equatable {
  /// Creates a [NotificationPreference].
  const NotificationPreference({
    required this.categoryKey,
    required this.channelKey,
    required this.isEnabled,
    this.isMandatory = false,
  });

  /// Notification category key.
  final String categoryKey;

  /// Delivery channel.
  final NotificationChannelKey channelKey;

  /// Whether enabled (locked `true` when [isMandatory]).
  final bool isEnabled;

  /// When `true`, toggle cannot be disabled by users.
  final bool isMandatory;

  /// Returns a copy with updated enabled flag (ignored if [isMandatory]).
  NotificationPreference copyWith({bool? isEnabled}) => NotificationPreference(
        categoryKey: categoryKey,
        channelKey: channelKey,
        isEnabled: isMandatory || (isEnabled ?? this.isEnabled),
        isMandatory: isMandatory,
      );

  @override
  List<Object?> get props => [categoryKey, channelKey, isEnabled, isMandatory];
}

/// Registered push device metadata (never exposes full raw FCM token).
@immutable
class ConnectedPushDevice extends Equatable {
  /// Creates a [ConnectedPushDevice].
  const ConnectedPushDevice({
    required this.deviceId,
    required this.platform,
    required this.displayLabel,
    required this.lastActiveAtUtc,
  });

  /// Backend device record identifier.
  final String deviceId;

  /// Platform label (`android`, `ios`, `web`).
  final String platform;

  /// Friendly display label.
  final String displayLabel;

  /// UTC timestamp when device last registered/refreshed.
  final DateTime lastActiveAtUtc;

  @override
  List<Object?> get props =>
      [deviceId, platform, displayLabel, lastActiveAtUtc];
}

/// Normalized remote push message payload.
@immutable
class RemoteNotificationPayload extends Equatable {
  /// Creates a [RemoteNotificationPayload].
  const RemoteNotificationPayload({
    required this.id,
    required this.title,
    required this.body,
    this.routeKey,
    this.routeParams = const <String, String>{},
  });

  /// Message identifier.
  final String id;

  /// Notification title.
  final String title;

  /// Notification body.
  final String body;

  /// Optional deep-link route key.
  final String? routeKey;

  /// Optional route parameters.
  final Map<String, String> routeParams;

  @override
  List<Object?> get props => [id, title, body, routeKey, routeParams];
}

/// Structured notification failure.
@immutable
class NotificationFailure extends Equatable {
  /// Creates a [NotificationFailure].
  const NotificationFailure({
    required this.code,
    required this.message,
  });

  /// Machine-readable error code.
  final String code;

  /// Safe diagnostic message.
  final String message;

  @override
  List<Object?> get props => [code, message];
}

/// Transport-agnostic live notification channel (zero `graphql_flutter` coupling).
///
abstract interface class NotificationLiveChannel {
  /// Streams real-time notification events.
  Stream<NotificationEvent> watchEvents();

  /// Requests reconnection after transient disconnect.
  Future<void> reconnect();
}

/// Maps notification `routeKey` + `params` to a validated internal route path.
abstract interface class NotificationRouteMapper {
  /// Returns a validated internal route path or `null` if unknown/untrusted.
  String? resolveRoute(String? routeKey, Map<String, String> params);
}

/// Push token source abstracting FCM permissions, tokens, and message streams.
abstract interface class PushTokenSource {
  /// Requests OS/browser push notification permission.
  Future<bool> requestPermission();

  /// Returns the push token (passing [webVapidKey] on Web) or `null` if unavailable.
  Future<String?> getToken({String? webVapidKey});

  /// Stream of rotated push tokens.
  Stream<String> get onTokenRefresh;

  /// Stream of foreground push payloads.
  Stream<RemoteNotificationPayload> get onForegroundMessage;

  /// Stream of payloads opened from background state.
  Stream<RemoteNotificationPayload> get onNotificationOpenedApp;

  /// Initial payload if app launched from terminated state via push tap.
  Future<RemoteNotificationPayload?> getInitialMessage();
}

/// Local notification display service (migrated from `app_shared`).
abstract interface class LocalNotificationService {
  /// Requests local notification permission.
  Future<bool> requestPermission();

  /// Displays a local OS notification.
  Future<void> show({
    required String id,
    required String title,
    required String body,
    String? payload,
  });

  /// Stream of tapped notification payloads.
  Stream<String> get taps;

  /// Cancels a single notification by [id].
  Future<void> cancel(String id);

  /// Cancels all active notifications.
  Future<void> cancelAll();

  /// Disposes resources.
  void dispose();
}

/// Presents foreground push notifications (mobile local OS banner vs Web in-app banner).
abstract interface class ForegroundNotificationPresenter {
  /// Presents [payload] while app is in foreground.
  Future<void> presentForeground(RemoteNotificationPayload payload);
}

/// Repository contract for inbox, unread count, preferences, and push devices.
abstract interface class NotificationRepository {
  /// Fetches current unread count.
  Future<Result<int, NotificationFailure>> getUnreadCount();

  /// Fetches a paginated inbox page.
  Future<Result<NotificationPage, NotificationFailure>> getPage({
    String? cursor,
    int pageSize = 20,
  });

  /// Marks a single notification read.
  Future<Result<void, NotificationFailure>> markRead(String notificationId);

  /// Marks all notifications read.
  Future<Result<void, NotificationFailure>> markAllRead();

  /// Deletes a single notification.
  Future<Result<void, NotificationFailure>> deleteNotification(
    String notificationId,
  );

  /// Clears all notifications.
  Future<Result<void, NotificationFailure>> clearAll();

  /// Loads notification preferences.
  Future<Result<List<NotificationPreference>, NotificationFailure>>
      getPreferences();

  /// Updates a preference (implementations must reject disabling mandatory categories).
  Future<Result<NotificationPreference, NotificationFailure>> updatePreference(
    NotificationPreference preference,
  );

  /// Lists connected push devices.
  Future<Result<List<ConnectedPushDevice>, NotificationFailure>> getDevices();

  /// Registers or updates a push token for this device.
  Future<Result<void, NotificationFailure>> registerDeviceToken(String token);

  /// Removes a connected push device.
  Future<Result<void, NotificationFailure>> removeDevice(String deviceId);
}
