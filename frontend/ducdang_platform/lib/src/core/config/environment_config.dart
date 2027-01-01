import 'package:equatable/equatable.dart';
import 'package:flutter/foundation.dart' show kDebugMode;

import 'service_endpoints_config.dart';

/// Supported deployment environment flavors.
///
enum AppEnvironmentFlavor {
  /// Local development environment.
  dev,

  /// Pre-production staging environment.
  staging,

  /// Production environment.
  prod,
}

/// Backend endpoint routing topology mode.
///
enum EndpointTopologyMode {
  /// All services accessed through a single API gateway origin.
  singleGateway,

  /// Services accessed via distinct microservice origins.
  multiService,
}

/// Thrown when client configuration violates transport-security or secret-key rules.
///
class PlatformConfigValidationException implements Exception {
  /// Creates a [PlatformConfigValidationException] carrying [violations].
  const PlatformConfigValidationException(this.violations);

  /// Human-readable validation failure diagnostics.
  final List<String> violations;

  @override
  String toString() =>
      'PlatformConfigValidationException(${violations.join('; ')})';
}

/// Validated, secret-free runtime environment configuration.
///
class EnvironmentConfig extends Equatable {
  const EnvironmentConfig._({
    required this.flavor,
    required this.endpoints,
    required this.topologyMode,
    required this.flags,
    required this.isDebugBuild,
  });

  /// Validates [endpoints] and [publicFlags] against TLS and forbidden-secret rules.
  factory EnvironmentConfig.validate({
    required AppEnvironmentFlavor flavor,
    required ServiceEndpointsConfig endpoints,
    EndpointTopologyMode topologyMode = EndpointTopologyMode.multiService,
    Map<String, String> publicFlags = const <String, String>{},
    bool isDebugBuild = kDebugMode,
  }) {
    final violations = <String>[];

    for (final entry in publicFlags.entries) {
      final key = entry.key.trim();
      for (final pattern in forbiddenSecretKeyPatterns) {
        if (pattern.hasMatch(key)) {
          violations.add(
            'Forbidden server-secret configuration key "$key" rejected '
            '(matched ${pattern.pattern}).',
          );
          break;
        }
      }
    }

    if (!isDebugBuild) {
      for (final entry in endpoints.services.entries) {
        final uri = Uri.tryParse(entry.value);
        if (uri == null ||
            (uri.scheme.toLowerCase() != 'https' &&
                uri.scheme.toLowerCase() != 'wss')) {
          violations.add(
            'Endpoint "${entry.key}" must use HTTPS/WSS in non-debug builds.',
          );
        }
      }
    }

    if (violations.isNotEmpty) {
      throw PlatformConfigValidationException(
        List<String>.unmodifiable(violations),
      );
    }

    return EnvironmentConfig._(
      flavor: flavor,
      endpoints: endpoints,
      topologyMode: topologyMode,
      flags: Map<String, String>.unmodifiable(publicFlags),
      isDebugBuild: isDebugBuild,
    );
  }

  /// Regex patterns rejected in client configuration (`Constitution VI.10`).
  static final List<RegExp> forbiddenSecretKeyPatterns =
      List<RegExp>.unmodifiable([
        RegExp(r'_SECRET$', caseSensitive: false),
        RegExp('^SECRET_', caseSensitive: false),
        RegExp('PRIVATE_KEY', caseSensitive: false),
        RegExp('API_SECRET', caseSensitive: false),
        RegExp('SIGNING_KEY', caseSensitive: false),
        RegExp('CLIENT_SECRET', caseSensitive: false),
        RegExp('SERVICE_ROLE_KEY', caseSensitive: false),
        RegExp('WEBHOOK_SECRET', caseSensitive: false),
      ]);

  /// Active environment flavor.
  final AppEnvironmentFlavor flavor;

  /// Validated service endpoints.
  final ServiceEndpointsConfig endpoints;

  /// Service routing topology mode.
  final EndpointTopologyMode topologyMode;

  /// Read-only public feature/environment flags.
  final Map<String, String> flags;

  /// Whether debug relaxations are permitted.
  final bool isDebugBuild;

  @override
  List<Object?> get props => [
    flavor,
    endpoints,
    topologyMode,
    flags,
    isDebugBuild,
  ];
}
