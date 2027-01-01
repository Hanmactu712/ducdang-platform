import 'package:material_ui/material_ui.dart';

/// Notification bell icon button with accessible unread count badge (`>=48dp`).
///
class NotificationBell extends StatelessWidget {
  /// Creates a [NotificationBell].
  const NotificationBell({
    required this.unreadCount,
    required this.onPressed,
    super.key,
  });

  /// Active unread notification count.
  final int unreadCount;

  /// Tap callback opening the notification center.
  final VoidCallback onPressed;

  @override
  Widget build(BuildContext context) {
    final label = unreadCount > 0
        ? 'Notifications, $unreadCount unread'
        : 'Notifications';
    return Semantics(
      button: true,
      label: label,
      child: IconButton(
        tooltip: label,
        constraints: const BoxConstraints(minWidth: 48, minHeight: 48),
        onPressed: onPressed,
        icon: unreadCount > 0
            ? Badge(
                label: Text(unreadCount > 99 ? '99+' : '$unreadCount'),
                child: const Icon(Icons.notifications_outlined),
              )
            : const Icon(Icons.notifications_outlined),
      ),
    );
  }
}
