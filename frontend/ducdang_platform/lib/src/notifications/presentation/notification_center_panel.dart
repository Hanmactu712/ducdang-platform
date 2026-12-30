import 'package:flutter/material.dart';
import '../../../core.dart';

import '../domain/notification_entities.dart';

/// Inbox panel rendering loading, empty, error+retry, or notification list
/// with mark-read and delete actions.
///
class NotificationCenterPanel extends StatelessWidget {
  /// Creates a [NotificationCenterPanel].
  const NotificationCenterPanel({
    required this.state,
    required this.onRetry,
    required this.onMarkRead,
    required this.onDelete,
    this.onOpenItem,
    this.onMarkAllRead,
    super.key,
  });

  /// Current inbox async state.
  final AsyncViewState<List<NotificationItem>> state;

  /// Retry callback for error state.
  final VoidCallback onRetry;

  /// Callback marking a notification read.
  final ValueChanged<String> onMarkRead;

  /// Callback deleting a notification.
  final ValueChanged<String> onDelete;

  /// Optional tap callback opening a notification destination.
  final ValueChanged<NotificationItem>? onOpenItem;

  /// Optional mark-all-read callback.
  final VoidCallback? onMarkAllRead;

  @override
  Widget build(BuildContext context) {
    return switch (state.status) {
      AsyncStatus.initial || AsyncStatus.loading => const Center(
          child: CircularProgressIndicator(),
        ),
      AsyncStatus.empty => const Center(
          child: Text('You are all caught up.'),
        ),
      AsyncStatus.failure => Center(
          child: Column(
            mainAxisSize: MainAxisSize.min,
            children: [
              Text(state.errorMessage ?? 'Unable to load notifications.'),
              const SizedBox(height: 8),
              FilledButton(onPressed: onRetry, child: const Text('Retry')),
            ],
          ),
        ),
      AsyncStatus.success => Column(
          children: [
            if (onMarkAllRead != null)
              Align(
                alignment: Alignment.centerRight,
                child: TextButton(
                  onPressed: onMarkAllRead,
                  child: const Text('Mark all read'),
                ),
              ),
            Expanded(
              child: ListView.builder(
                itemCount: state.data?.length ?? 0,
                itemBuilder: (context, index) {
                  final item = state.data![index];
                  return ListTile(
                    leading: Icon(
                      item.isRead
                          ? Icons.notifications_none
                          : Icons.notifications_active,
                    ),
                    title: Text(item.title),
                    subtitle: Text(item.body),
                    onTap: () {
                      if (!item.isRead) onMarkRead(item.id);
                      onOpenItem?.call(item);
                    },
                    trailing: IconButton(
                      tooltip: 'Delete notification',
                      icon: const Icon(Icons.delete_outline),
                      onPressed: () => onDelete(item.id),
                    ),
                  );
                },
              ),
            ),
          ],
        ),
    };
  }
}
