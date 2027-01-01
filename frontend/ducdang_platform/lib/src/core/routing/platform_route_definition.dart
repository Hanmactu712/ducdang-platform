import 'dart:async';

import 'package:go_router/go_router.dart';
import 'package:material_ui/material_ui.dart';

/// Per-route redirect guard evaluated before building a destination.
///
typedef PlatformRouteGuard = FutureOr<String?> Function(
  BuildContext context,
  GoRouterState state,
);

/// Builds a custom [Page] wrapping a validated route widget.
typedef PlatformTransitionPageBuilder = Page<dynamic> Function(
  BuildContext context,
  GoRouterState state,
  Widget child,
);

/// Typed parameter validation rule evaluated prior to route construction.
///
class PlatformRouteParamRule<T> {
  /// Creates a [PlatformRouteParamRule].
  const PlatformRouteParamRule({
    required this.name,
    required this.parse,
    this.isRequired = true,
  });

  /// Path or query parameter key.
  final String name;

  /// Validation/parser returning `null` when invalid.
  final T? Function(String? raw) parse;

  /// Whether a missing or empty value routes to the not-found view.
  final bool isRequired;
}

/// Validated path and query parameter bundle passed into route builders.
///
class PlatformValidatedRouteData {
  /// Creates a [PlatformValidatedRouteData].
  const PlatformValidatedRouteData({
    required this.state,
    required this.pathParams,
    required this.queryParams,
  });

  /// Underlying [GoRouterState].
  final GoRouterState state;

  /// Parsed path parameters keyed by rule name.
  final Map<String, Object?> pathParams;

  /// Parsed query parameters keyed by rule name.
  final Map<String, Object?> queryParams;

  /// Returns validated non-null parameter [name].
  T param<T>(String name) {
    final value = pathParams[name] ?? queryParams[name];
    if (value is T) return value;
    throw StateError('Validated route parameter "$name" of type $T missing.');
  }

  /// Returns optional validated parameter [name].
  T? optionalParam<T>(String name) {
    final value = pathParams[name] ?? queryParams[name];
    return value is T ? value : null;
  }
}

/// Declarative route specification supporting public legal bypass flags,
/// focused-workspace layout hints, typed parameter validation, and guards.
///
class PlatformRouteDefinition {
  /// Creates a [PlatformRouteDefinition].
  const PlatformRouteDefinition({
    required this.path,
    required this.name,
    required this.pageBuilder,
    this.isPublicLegalRoute = false,
    this.isFocusedWorkspaceRoute = false,
    this.pathParams = const <PlatformRouteParamRule<dynamic>>[],
    this.queryParams = const <PlatformRouteParamRule<dynamic>>[],
    this.guards = const <PlatformRouteGuard>[],
    this.transitionPageBuilder,
    this.routes = const <PlatformRouteDefinition>[],
  });

  /// GoRouter path pattern.
  final String path;

  /// Unique route name.
  final String name;

  /// Builder invoked after parameter validation succeeds.
  final Widget Function(BuildContext context, PlatformValidatedRouteData data)
  pageBuilder;

  /// When `true`, route bypasses auth, 2FA, pending-deletion, and inactivity-lock guards.
  final bool isPublicLegalRoute;

  /// When `true`, full legal footers collapse to a compact drawer/rail entry.
  final bool isFocusedWorkspaceRoute;

  /// Validation rules for path parameters.
  final List<PlatformRouteParamRule<dynamic>> pathParams;

  /// Validation rules for query parameters.
  final List<PlatformRouteParamRule<dynamic>> queryParams;

  /// Optional ordered redirect guards.
  final List<PlatformRouteGuard> guards;

  /// Optional custom [Page] builder.
  final PlatformTransitionPageBuilder? transitionPageBuilder;

  /// Nested child route definitions.
  final List<PlatformRouteDefinition> routes;

  /// Builds a URI-encoded location string for navigation.
  String location({
    Map<String, String> pathParameters = const <String, String>{},
    Map<String, String> queryParameters = const <String, String>{},
  }) {
    var resolvedPath = path;
    resolvedPath = resolvedPath.replaceAllMapped(RegExp(':([A-Za-z0-9_]+)'), (
      m,
    ) {
      final key = m.group(1)!;
      final raw = pathParameters[key];
      if (raw == null || raw.isEmpty) {
        throw ArgumentError.value(
          pathParameters,
          'pathParameters',
          'Missing required path parameter "$key" for route "$path".',
        );
      }
      return Uri.encodeComponent(raw);
    });
    final filtered = <String, String>{
      for (final e in queryParameters.entries)
        if (e.value.isNotEmpty) e.key: e.value,
    };
    if (filtered.isEmpty) return resolvedPath;
    return Uri(path: resolvedPath, queryParameters: filtered).toString();
  }

  /// Compiles this definition into a [GoRoute].
  GoRoute toGoRoute({
    required GoRouterWidgetBuilder notFoundBuilder,
    GlobalKey<NavigatorState>? parentNavigatorKey,
  }) {
    return GoRoute(
      path: path,
      name: name,
      parentNavigatorKey: parentNavigatorKey,
      redirect: guards.isEmpty
          ? null
          : (context, state) async {
              for (final guard in guards) {
                final target = await guard(context, state);
                if (target != null) return target;
              }
              return null;
            },
      pageBuilder: (context, state) {
        final validated = _validate(state);
        final child = validated == null
            ? notFoundBuilder(context, state)
            : pageBuilder(context, validated);
        if (transitionPageBuilder != null) {
          return transitionPageBuilder!(context, state, child);
        }
        return MaterialPage<void>(key: state.pageKey, child: child);
      },
      routes: routes
          .map((child) => child.toGoRoute(notFoundBuilder: notFoundBuilder))
          .toList(growable: false),
    );
  }

  PlatformValidatedRouteData? _validate(GoRouterState state) {
    final parsedPath = <String, Object?>{};
    for (final rule in pathParams) {
      final raw = state.pathParameters[rule.name];
      if (raw == null || raw.isEmpty) {
        if (rule.isRequired) return null;
        continue;
      }
      final parsed = rule.parse(raw);
      if (parsed == null) return null;
      parsedPath[rule.name] = parsed;
    }

    final parsedQuery = <String, Object?>{};
    for (final rule in queryParams) {
      final raw = state.uri.queryParameters[rule.name];
      if (raw == null || raw.isEmpty) {
        if (rule.isRequired) return null;
        continue;
      }
      final parsed = rule.parse(raw);
      if (parsed == null) return null;
      parsedQuery[rule.name] = parsed;
    }

    return PlatformValidatedRouteData(
      state: state,
      pathParams: Map<String, Object?>.unmodifiable(parsedPath),
      queryParams: Map<String, Object?>.unmodifiable(parsedQuery),
    );
  }
}
