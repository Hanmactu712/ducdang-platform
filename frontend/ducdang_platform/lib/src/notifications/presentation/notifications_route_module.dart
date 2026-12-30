import 'package:flutter/widgets.dart';
import '../../../core.dart';

/// Declarative route module contributing inbox, preferences, and connected
/// devices routes to host routers.
///
class NotificationsRouteModule implements PlatformRouteModule {
  /// Creates a [NotificationsRouteModule].
  const NotificationsRouteModule({
    required this.inboxBuilder,
    this.preferencesBuilder,
    this.devicesBuilder,
    this.inboxPath = '/notifications',
    this.preferencesPath = '/settings/notifications',
    this.devicesPath = '/settings/devices',
  });

  /// Inbox route builder.
  final WidgetBuilder inboxBuilder;

  /// Optional preferences route builder.
  final WidgetBuilder? preferencesBuilder;

  /// Optional connected devices route builder.
  final WidgetBuilder? devicesBuilder;

  /// Inbox route path.
  final String inboxPath;

  /// Preferences route path.
  final String preferencesPath;

  /// Connected devices route path.
  final String devicesPath;

  @override
  List<PlatformRouteDefinition> get routes => [
        PlatformRouteDefinition(
          path: inboxPath,
          name: 'notifications_inbox',
          pageBuilder: (context, _) => inboxBuilder(context),
        ),
        if (preferencesBuilder != null)
          PlatformRouteDefinition(
            path: preferencesPath,
            name: 'notifications_preferences',
            pageBuilder: (context, _) => preferencesBuilder!(context),
          ),
        if (devicesBuilder != null)
          PlatformRouteDefinition(
            path: devicesPath,
            name: 'notifications_devices',
            pageBuilder: (context, _) => devicesBuilder!(context),
          ),
      ];
}
