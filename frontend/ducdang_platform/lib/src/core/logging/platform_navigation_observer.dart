import 'package:flutter/widgets.dart';

import 'monitoring_facade.dart';
import 'platform_logger.dart';

/// [NavigatorObserver] recording sanitized route breadcrumbs to [MonitoringFacade]
/// and optional [PlatformLogger].
///
class PlatformNavigationObserver extends NavigatorObserver {
  /// Creates a [PlatformNavigationObserver].
  PlatformNavigationObserver({
    this.monitoring,
    this.logger,
  });

  /// Optional monitoring facade receiving route breadcrumbs.
  final MonitoringFacade? monitoring;

  /// Optional structured logger receiving route change events.
  final PlatformLogger? logger;

  @override
  void didPush(Route<dynamic> route, Route<dynamic>? previousRoute) {
    super.didPush(route, previousRoute);
    _record('push', route);
  }

  @override
  void didPop(Route<dynamic> route, Route<dynamic>? previousRoute) {
    super.didPop(route, previousRoute);
    _record('pop', route);
  }

  @override
  void didReplace({Route<dynamic>? newRoute, Route<dynamic>? oldRoute}) {
    super.didReplace(newRoute: newRoute, oldRoute: oldRoute);
    if (newRoute != null) {
      _record('replace', newRoute);
    }
  }

  void _record(String action, Route<dynamic> route) {
    final name = route.settings.name ?? route.runtimeType.toString();
    monitoring?.addBreadcrumb(
      'nav:$action $name',
      attributes: <String, Object?>{'action': action, 'route': name},
    );
    logger?.trace(
      'Navigation $action: $name',
      attributes: <String, Object?>{'action': action, 'route': name},
    );
  }
}
