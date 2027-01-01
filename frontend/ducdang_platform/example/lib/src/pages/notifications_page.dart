import 'package:ducdang_platform/ducdang_platform.dart';
import 'package:flutter_bloc/flutter_bloc.dart';
import 'package:go_router/go_router.dart';
import 'package:material_ui/material_ui.dart';

import '../showcase_services.dart';
import '../widgets/showcase_section.dart';

/// Showcases `notifications.dart`: bell, inbox, categories, switches, prefs & devices.
class NotificationsPage extends StatefulWidget {
  /// Creates a [NotificationsPage].
  const new({required this.services, super.key});

  /// Shared sandbox services.
  final ShowcaseServices services;

  @override
  State<NotificationsPage> createState() => _NotificationsPageState();
}

class _NotificationsPageState extends State<NotificationsPage> {
  int _simCounter = 1;

  void _simulateIncomingEvent() {
    widget.services.notificationLiveChannel.emitEvent(
      NotificationEvent(
        kind: NotificationEventKind.created,
        unreadCountDelta: 1,
        item: NotificationItem(
          id: 'sim-$_simCounter',
          title: 'Simulated Alert #$_simCounter',
          body: 'Live notification pushed via SandboxNotificationLiveChannel.',
          categoryKey: 'system',
          isRead: false,
          createdAtUtc: DateTime.now().toUtc(),
          routeKey: 'home',
        ),
      ),
    );
    setState(() => _simCounter++);
  }

  void _simulateDisconnect() {
    widget.services.notificationLiveChannel.emitError(
      StateError('Simulated channel disconnect'),
    );
  }

  Future<void> _simulateReconnect() async {
    await widget.services.notificationLiveChannel.reconnect();
  }

  @override
  Widget build(BuildContext context) {
    final semantic =
        Theme.of(context).extension<PlatformSemanticColors>() ??
        PlatformSemanticColors.light;

    return CanonicalConstrainedFeed(
      maxWidth: 1080,
      children: [
        // 1. Live Channel Controls & NotificationBell
        ShowcaseSection(
          title: 'Live Channel Controls & NotificationBell',
          subtitle: 'Emit synthetic live events, trigger polling fallback, or reconnect.',
          barrelTag: 'notifications.dart',
          child: BlocBuilder<UnreadCountCubit, UnreadCountState>(
            builder: (context, unreadState) {
              return Column(
                crossAxisAlignment: CrossAxisAlignment.start,
                children: [
                  Row(
                    children: [
                      NotificationBell(
                        unreadCount: unreadState.count,
                        onPressed: () => PlatformSnackBar.show(
                          context,
                          'Unread count: ${unreadState.count}',
                        ),
                      ),
                      const SizedBox(width: PlatformSpacing.sm),
                      PlatformStatusBadge(
                        label: unreadState.isPollingFallback
                            ? 'Polling Fallback'
                            : 'Live Connected',
                        color: unreadState.isPollingFallback
                            ? semantic.warning
                            : semantic.success,
                      ),
                      const SizedBox(width: PlatformSpacing.sm),
                      const MandatoryCategoryBadge(),
                    ],
                  ),
                  const SizedBox(height: PlatformSpacing.md),
                  Wrap(
                    spacing: PlatformSpacing.sm,
                    runSpacing: PlatformSpacing.sm,
                    children: [
                      PlatformButton(
                        label: 'Emit Created (+1)',
                        icon: Icons.notifications_active_outlined,
                        onPressed: _simulateIncomingEvent,
                      ),
                      PlatformButton(
                        label: 'Simulate Disconnect',
                        variant: PlatformButtonVariant.danger,
                        onPressed: _simulateDisconnect,
                      ),
                      PlatformButton(
                        label: 'Reconnect',
                        variant: PlatformButtonVariant.secondary,
                        onPressed: _simulateReconnect,
                      ),
                      PlatformButton(
                        label: 'Full ConnectedDevicesView',
                        variant: PlatformButtonVariant.text,
                        onPressed: () => context.push('/preview/devices'),
                      ),
                    ],
                  ),
                ],
              );
            },
          ),
        ),
        const SizedBox(height: PlatformSpacing.lg),

        // 2. NotificationCenterPanel
        ShowcaseSection(
          title: 'NotificationCenterPanel',
          subtitle:
              'Paginated inbox with optimistic mark-read and delete actions.',
          barrelTag: 'notifications.dart',
          child: SizedBox(
            height: 220,
            child:
                BlocBuilder<
                  NotificationCenterCubit,
                  AsyncViewState<List<NotificationItem>>
                >(
                  builder: (context, state) {
                    return NotificationCenterPanel(
                      state: state,
                      onRetry:
                          widget.services.notificationCenterCubit.loadInitial,
                      onMarkRead:
                          widget.services.notificationCenterCubit.markRead,
                      onDelete: widget.services.notificationCenterCubit.delete,
                      onOpenItem: (item) => PlatformSnackBar.show(
                        context,
                        'Opened "${item.title}"',
                      ),
                    );
                  },
                ),
          ),
        ),
        const SizedBox(height: PlatformSpacing.lg),

        // 3. NotificationPreferencesView, CategoryTile & ChannelSwitchRow
        ShowcaseSection(
          title: 'NotificationPreferencesView & Mandatory Category Lock',
          subtitle: 'Security notifications remain locked ON with MandatoryCategoryBadge.',
          barrelTag: 'notifications.dart',
          child: SizedBox(
            height: 220,
            child:
                BlocBuilder<
                  NotificationPreferencesCubit,
                  AsyncViewState<List<NotificationPreference>>
                >(
                  builder: (context, state) {
                    return NotificationPreferencesView(
                      state: state,
                      onRetry:
                          widget.services.notificationPreferencesCubit.load,
                      onToggle: (pref, enabled) => widget
                          .services
                          .notificationPreferencesCubit
                          .toggle(pref, enabled: enabled),
                    );
                  },
                ),
          ),
        ),
        const SizedBox(height: PlatformSpacing.lg),

        // 4. ConnectedDevicesView inline preview
        ShowcaseSection(
          title: 'ConnectedDevicesView',
          subtitle: 'Registered push devices with optimistic removal.',
          barrelTag: 'notifications.dart',
          child: SizedBox(
            height: 160,
            child:
                BlocBuilder<
                  ConnectedDevicesCubit,
                  AsyncViewState<List<ConnectedPushDevice>>
                >(
                  builder: (context, state) {
                    return ConnectedDevicesView(
                      state: state,
                      onRetry: widget.services.connectedDevicesCubit.load,
                      onRemoveDevice:
                          widget.services.connectedDevicesCubit.removeDevice,
                    );
                  },
                ),
          ),
        ),
      ],
    );
  }
}
