import 'package:flutter/widgets.dart';
import 'package:go_router/go_router.dart';

import 'platform_route_module.dart';
import 'stream_listenable_adapter.dart';

/// Disposable handle pairing a compiled [GoRouter] with owned refresh listeners.
///
class ManagedGoRouter {
  /// Creates a [ManagedGoRouter].
  ManagedGoRouter({
    required this.router,
    List<Listenable> ownedListeners = const <Listenable>[],
  }) : _ownedListeners = List<Listenable>.unmodifiable(ownedListeners);

  /// Configured [GoRouter] instance.
  final GoRouter router;

  final List<Listenable> _ownedListeners;

  /// Read-only list of listeners disposed alongside [router].
  List<Listenable> get ownedListeners => _ownedListeners;

  /// Disposes owned [ChangeNotifier] listeners and the underlying [GoRouter].
  void dispose() {
    for (final listener in _ownedListeners) {
      if (listener is ChangeNotifier) {
        listener.dispose();
      }
    }
    router.dispose();
  }
}

/// Factory assembling [PlatformRouteModule]s and stream refresh adapters into a
/// lifecycle-managed [ManagedGoRouter].
///
abstract final class PlatformRouterFactory {
  /// Compiles [modules] and [extraRoutes] into a [ManagedGoRouter].
  static ManagedGoRouter create({
    required GoRouterWidgetBuilder notFoundBuilder,
    List<PlatformRouteModule> modules = const <PlatformRouteModule>[],
    List<RouteBase> extraRoutes = const <RouteBase>[],
    GlobalKey<NavigatorState>? navigatorKey,
    String initialLocation = '/',
    List<Stream<Object?>> refreshStreams = const <Stream<Object?>>[],
    List<Listenable> extraListenables = const <Listenable>[],
    GoRouterRedirect? redirect,
    List<NavigatorObserver>? observers,
  }) {
    final compiledRoutes = <RouteBase>[
      for (final module in modules)
        for (final def in module.routes)
          def.toGoRoute(notFoundBuilder: notFoundBuilder),
      ...extraRoutes,
    ];

    final ownedListeners = <ChangeNotifier>[
      for (final stream in refreshStreams) StreamListenableAdapter(stream),
    ];

    final allListenables = <Listenable>[
      ...ownedListeners,
      ...extraListenables,
    ];

    final Listenable? refreshListenable;
    if (allListenables.isEmpty) {
      refreshListenable = null;
    } else if (allListenables.length == 1) {
      refreshListenable = allListenables.first;
    } else {
      refreshListenable = Listenable.merge(allListenables);
    }

    final router = GoRouter(
      navigatorKey: navigatorKey,
      initialLocation: initialLocation,
      refreshListenable: refreshListenable,
      redirect: redirect,
      observers: observers,
      errorBuilder: notFoundBuilder,
      routes: compiledRoutes,
    );

    return ManagedGoRouter(
      router: router,
      ownedListeners: ownedListeners,
    );
  }
}
