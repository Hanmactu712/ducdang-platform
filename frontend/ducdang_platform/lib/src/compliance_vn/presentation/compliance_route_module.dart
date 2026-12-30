import 'package:flutter/widgets.dart';
import '../../../core.dart';

import '../domain/moit_entities.dart';

/// Route module exposing `/legal` and all 7 mandatory MoIT disclosure routes
/// marked with `isPublicLegalRoute: true`.
///
class ComplianceRouteModule implements PlatformRouteModule {
  /// Creates a [ComplianceRouteModule].
  const ComplianceRouteModule({
    required this.hubBuilder,
    required this.disclosureBuilder,
  });

  /// Builds `/legal` hub screen.
  final WidgetBuilder hubBuilder;

  /// Builds a disclosure screen for a given [DisclosureType].
  final Widget Function(BuildContext context, DisclosureType type)
      disclosureBuilder;

  @override
  List<PlatformRouteDefinition> get routes => [
        PlatformRouteDefinition(
          path: '/legal',
          name: 'legal_hub',
          isPublicLegalRoute: true,
          pageBuilder: (context, _) => hubBuilder(context),
        ),
        for (final type in DisclosureType.values)
          PlatformRouteDefinition(
            path: type.routePath,
            name: 'legal_${type.name}',
            isPublicLegalRoute: true,
            pageBuilder: (context, _) => disclosureBuilder(context, type),
          ),
      ];
}
