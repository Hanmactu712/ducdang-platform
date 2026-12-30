import 'platform_route_definition.dart';

/// Feature-level module contributing declarative routes to the router factory.
///
abstract interface class PlatformRouteModule {
  /// Route definitions contributed by this module.
  List<PlatformRouteDefinition> get routes;
}
