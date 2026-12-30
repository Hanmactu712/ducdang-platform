import 'dart:async';
import 'dart:io';

import 'package:ducdang_platform/core.dart';
import 'package:ducdang_platform/notifications.dart';
import 'package:flutter/material.dart';
import 'package:flutter_test/flutter_test.dart';

class _FailingNotificationRepo implements NotificationRepository {
  static const _err = NotificationFailure(code: 'ERR', message: 'boom');

  @override
  Future<Result<int, NotificationFailure>> getUnreadCount() async =>
      const Result.error(_err);

  @override
  Future<Result<NotificationPage, NotificationFailure>> getPage({
    String? cursor,
    int pageSize = 20,
  }) async =>
      const Result.error(_err);

  @override
  Future<Result<void, NotificationFailure>> markRead(String id) async =>
      const Result.error(_err);

  @override
  Future<Result<void, NotificationFailure>> markAllRead() async =>
      const Result.error(_err);

  @override
  Future<Result<void, NotificationFailure>> deleteNotification(
    String id,
  ) async =>
      const Result.error(_err);

  @override
  Future<Result<void, NotificationFailure>> clearAll() async =>
      const Result.error(_err);

  @override
  Future<Result<List<NotificationPreference>, NotificationFailure>>
      getPreferences() async => const Result.error(_err);

  @override
  Future<Result<NotificationPreference, NotificationFailure>> updatePreference(
    NotificationPreference preference,
  ) async =>
      const Result.error(_err);

  @override
  Future<Result<List<ConnectedPushDevice>, NotificationFailure>>
      getDevices() async => const Result.error(_err);

  @override
  Future<Result<void, NotificationFailure>> removeDevice(
    String deviceId,
  ) async =>
      const Result.error(_err);

  @override
  Future<Result<void, NotificationFailure>> registerDeviceToken(
    String token,
  ) async =>
      const Result.error(_err);
}

class _FakePushTokenSource implements PushTokenSource {
  _FakePushTokenSource();
  final bool granted = true;
  final String? token = 'fcm-tok-1';
  final StreamController<RemoteNotificationPayload> fg =
      StreamController<RemoteNotificationPayload>.broadcast();
  final StreamController<String> refreshed =
      StreamController<String>.broadcast();
  final StreamController<RemoteNotificationPayload> opened =
      StreamController<RemoteNotificationPayload>.broadcast();

  @override
  Future<bool> requestPermission() async => granted;

  @override
  Future<String?> getToken({String? webVapidKey}) async => token;

  @override
  Stream<String> get onTokenRefresh => refreshed.stream;

  @override
  Stream<RemoteNotificationPayload> get onForegroundMessage => fg.stream;

  @override
  Stream<RemoteNotificationPayload> get onNotificationOpenedApp =>
      opened.stream;

  @override
  Future<RemoteNotificationPayload?> getInitialMessage() async => null;

  Future<void> dispose() async {
    await fg.close();
    await refreshed.close();
    await opened.close();
  }
}

class _FakeLocalNotificationService implements LocalNotificationService {
  final List<String> shown = <String>[];
  final StreamController<String> _taps = StreamController<String>.broadcast();

  @override
  Future<bool> requestPermission() async => true;

  @override
  Future<void> show({
    required String id,
    required String title,
    required String body,
    String? payload,
  }) async {
    shown.add('$id|$title|$body|$payload');
  }

  @override
  Stream<String> get taps => _taps.stream;

  @override
  Future<void> cancel(String id) async {}

  @override
  Future<void> cancelAll() async {}

  @override
  void dispose() {
    unawaited(_taps.close());
  }
}

class _SimpleRouteMapper implements NotificationRouteMapper {
  @override
  String? resolveRoute(String? routeKey, Map<String, String> params) =>
      routeKey == 'order' ? '/orders/${params['id']}' : null;
}

void main() {
  test('SW template contains all 6 required placeholders', () {
    final content =
        File('assets/web/firebase-messaging-sw.template.js').readAsStringSync();
    for (final placeholder in const [
      '__FIREBASE_SDK_PATH__',
      '__FIREBASE_CONFIG_JSON__',
      '__DEFAULT_TITLE__',
      '__DEFAULT_BODY__',
      '__ICON_PATH__',
      '__ROUTE_MAP_JSON__',
    ]) {
      expect(content, contains(placeholder));
    }
  });

  test(
      'UnreadCountCubit updates live, falls back to polling on error, and recovers on reconnect',
      () async {
    final repo = SandboxNotificationRepository();
    final channel = SandboxNotificationLiveChannel();
    final cubit = UnreadCountCubit(
      repository: repo,
      liveChannel: channel,
      pollingInterval: const Duration(milliseconds: 50),
    );
    await cubit.start();
    expect(cubit.state.count, 1);

    channel.emitEvent(
      const NotificationEvent(kind: NotificationEventKind.created),
    );
    await Future<void>.delayed(Duration.zero);
    expect(cubit.state.count, 2);

    channel.emitError(Exception('ws drop'));
    await Future<void>.delayed(Duration.zero);
    expect(cubit.state.isPollingFallback, isTrue);

    await channel.reconnect();
    await Future<void>.delayed(Duration.zero);
    expect(cubit.state.isPollingFallback, isFalse);

    await cubit.close();
    await channel.dispose();
  });

  test(
      'NotificationCenterCubit, PreferencesCubit, and ConnectedDevicesCubit cover CRUD & mandatory lock',
      () async {
    final repo = SandboxNotificationRepository();
    final center = NotificationCenterCubit(repository: repo);
    await center.loadInitial();
    expect(center.state.data?.length, 1);
    await center.markRead('n1');
    expect(center.state.data?.single.isRead, isTrue);
    await center.delete('n1');
    expect(center.state.status, AsyncStatus.empty);

    final prefs = NotificationPreferencesCubit(repository: repo);
    await prefs.load();
    final mandatory = prefs.state.data!.firstWhere((p) => p.isMandatory);
    await prefs.toggle(mandatory, enabled: false);
    expect(
      prefs.state.data!.firstWhere((p) => p.isMandatory).isEnabled,
      isTrue,
    );

    final devices = ConnectedDevicesCubit(repository: repo);
    await devices.load();
    expect(devices.state.data?.length, 1);
    await devices.removeDevice('dev-1');
    expect(devices.state.status, AsyncStatus.empty);

    await center.close();
    await prefs.close();
    await devices.close();
  });

  testWidgets('NotificationBell renders >=48dp accessible badge button',
      (tester) async {
    var tapped = false;
    await tester.pumpWidget(
      MaterialApp(
        home: Scaffold(
          body: NotificationBell(
            unreadCount: 5,
            onPressed: () => tapped = true,
          ),
        ),
      ),
    );
    expect(find.text('5'), findsOneWidget);
    final size = tester.getSize(find.byType(NotificationBell));
    expect(size.width, greaterThanOrEqualTo(48));
    expect(size.height, greaterThanOrEqualTo(48));
    await tester.tap(find.byType(NotificationBell));
    expect(tapped, isTrue);
  });

  test(
      'Notification cubits handle failure rollbacks, PushRegistrationCubit, and ForegroundNotificationPresenter',
      () async {
    final repo = SandboxNotificationRepository();
    final failing = _FailingNotificationRepo();

    // Unread count delta + error silence + polling tick
    final channel = SandboxNotificationLiveChannel();
    final unread = UnreadCountCubit(
      repository: repo,
      liveChannel: channel,
      pollingInterval: const Duration(milliseconds: 20),
    );
    await unread.start();
    channel.emitEvent(
      const NotificationEvent(
        kind: NotificationEventKind.readChanged,
        unreadCountDelta: -1,
      ),
    );
    await Future<void>.delayed(Duration.zero);
    expect(unread.state.count, 0);
    channel.emitError(Exception('drop'));
    await Future<void>.delayed(const Duration(milliseconds: 40));
    await unread.close();
    await channel.dispose();

    // Failing repo covers error branches across center, prefs, devices
    final failCenter = NotificationCenterCubit(repository: failing);
    await failCenter.loadInitial();
    expect(failCenter.state.status, AsyncStatus.failure);
    await failCenter.markRead('x');
    await failCenter.delete('x');
    await failCenter.loadMore();
    await failCenter.close();

    final failPrefs = NotificationPreferencesCubit(repository: failing);
    await failPrefs.load();
    expect(failPrefs.state.status, AsyncStatus.failure);
    await failPrefs.toggle(
      const NotificationPreference(
        categoryKey: 'promo',
        channelKey: NotificationChannelKey.push,
        isEnabled: true,
      ),
      enabled: false,
    );
    await failPrefs.close();

    final okPrefs = NotificationPreferencesCubit(repository: repo);
    await okPrefs.load();
    final optional = okPrefs.state.data!.firstWhere((p) => !p.isMandatory);
    await okPrefs.toggle(optional, enabled: !optional.isEnabled);
    await okPrefs.close();

    final failDevices = ConnectedDevicesCubit(repository: failing);
    await failDevices.load();
    expect(failDevices.state.status, AsyncStatus.failure);
    await failDevices.removeDevice('d1');
    await failDevices.close();

    // Push registration + foreground presentation + deferred deep-link
    final tokenSrc = _FakePushTokenSource();
    final deepLinks = InMemoryDeferredDeepLinkStore();
    String? bannerTitle;
    final mobileLocal = _FakeLocalNotificationService();
    final mobilePresenter = DefaultForegroundNotificationPresenter(
      localNotifications: mobileLocal,
      isWebOverride: false,
    );
    final webPresenter = DefaultForegroundNotificationPresenter(
      onWebBanner: (p) => bannerTitle = p.title,
      isWebOverride: true,
    );
    final push = PushRegistrationCubit(
      tokenSource: tokenSrc,
      repository: repo,
      routeMapper: _SimpleRouteMapper(),
      deferredDeepLinkStore: deepLinks,
      foregroundPresenter: mobilePresenter,
    );
    await push.initialize();
    expect(push.state, 'fcm-tok-1');
    const payload = RemoteNotificationPayload(
      id: 'p1',
      title: 'Order paid',
      body: 'Ready',
      routeKey: 'order',
      routeParams: {'id': '42'},
    );
    tokenSrc.fg.add(payload);
    await Future<void>.delayed(Duration.zero);
    expect(mobileLocal.shown.single, contains('Order paid'));
    await webPresenter.presentForeground(payload);
    expect(bannerTitle, 'Order paid');
    expect(push.handleTap(payload, isAuthenticated: false), isNull);
    expect(deepLinks.consumePendingRoute(), '/orders/42');
    expect(push.handleTap(payload, isAuthenticated: true), '/orders/42');
    await push.close();
    await tokenSrc.dispose();

    // Sandbox repository helpers
    await repo.registerDeviceToken('t');
    await repo.markAllRead();
    await repo.clearAll();
  });
}
