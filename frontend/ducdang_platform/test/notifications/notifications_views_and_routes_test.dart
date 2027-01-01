import 'package:ducdang_platform/core.dart';
import 'package:ducdang_platform/notifications.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:material_ui/material_ui.dart';

void main() {
  testWidgets(
    'NotificationCenterPanel covers loading, empty, failure, and success',
    (tester) async {
      var retried = false;
      await tester.pumpWidget(
        MaterialApp(
          home: Scaffold(
            body: NotificationCenterPanel(
              state: const AsyncViewState<List<NotificationItem>>(
                status: AsyncStatus.failure,
                errorMessage: 'Network down',
              ),
              onRetry: () => retried = true,
              onMarkRead: (_) {},
              onDelete: (_) {},
            ),
          ),
        ),
      );
      await tester.tap(find.text('Retry'));
      expect(retried, isTrue);

      await tester.pumpWidget(
        MaterialApp(
          home: Scaffold(
            body: NotificationCenterPanel(
              state: const AsyncViewState<List<NotificationItem>>(
                status: AsyncStatus.empty,
              ),
              onRetry: () {},
              onMarkRead: (_) {},
              onDelete: (_) {},
            ),
          ),
        ),
      );
      expect(find.text('You are all caught up.'), findsOneWidget);

      String? markedId;
      String? deletedId;
      await tester.pumpWidget(
        MaterialApp(
          home: Scaffold(
            body: NotificationCenterPanel(
              state: AsyncViewState<List<NotificationItem>>(
                status: AsyncStatus.success,
                data: [
                  NotificationItem(
                    id: 'n1',
                    title: 'Order fulfilled',
                    body: 'Your order is ready',
                    categoryKey: 'billing',
                    isRead: false,
                    createdAtUtc: DateTime.utc(2026, 12, 27),
                  ),
                ],
              ),
              onRetry: () {},
              onMarkRead: (id) => markedId = id,
              onDelete: (id) => deletedId = id,
              onMarkAllRead: () {},
            ),
          ),
        ),
      );
      await tester.tap(find.text('Order fulfilled'));
      expect(markedId, 'n1');
      await tester.tap(find.byIcon(Icons.delete_outline));
      expect(deletedId, 'n1');
    },
  );

  testWidgets(
    'NotificationPreferencesView, ConnectedDevicesView, and NotificationsRouteModule',
    (tester) async {
      await tester.pumpWidget(
        MaterialApp(
          home: Scaffold(
            body: NotificationPreferencesView(
              state: const AsyncViewState<List<NotificationPreference>>(
                status: AsyncStatus.success,
                data: [
                  NotificationPreference(
                    categoryKey: 'security',
                    channelKey: NotificationChannelKey.inApp,
                    isEnabled: true,
                    isMandatory: true,
                  ),
                  NotificationPreference(
                    categoryKey: 'marketing',
                    channelKey: NotificationChannelKey.push,
                    isEnabled: false,
                  ),
                ],
              ),
              onRetry: () {},
              onToggle: (_, _) {},
            ),
          ),
        ),
      );
      expect(find.byType(MandatoryCategoryBadge), findsWidgets);

      String? removed;
      await tester.pumpWidget(
        MaterialApp(
          home: Scaffold(
            body: ConnectedDevicesView(
              state: AsyncViewState<List<ConnectedPushDevice>>(
                status: AsyncStatus.success,
                data: [
                  ConnectedPushDevice(
                    deviceId: 'dev-1',
                    platform: 'web',
                    displayLabel: 'Chrome',
                    lastActiveAtUtc: DateTime.utc(2026, 12, 27),
                  ),
                ],
              ),
              onRetry: () {},
              onRemoveDevice: (id) => removed = id,
            ),
          ),
        ),
      );
      await tester.tap(find.byIcon(Icons.delete_outline));
      expect(removed, 'dev-1');

      final module = NotificationsRouteModule(
        inboxBuilder: (_) => const SizedBox.shrink(),
        preferencesBuilder: (_) => const SizedBox.shrink(),
        devicesBuilder: (_) => const SizedBox.shrink(),
      );
      expect(module.routes.length, 3);
    },
  );
}
