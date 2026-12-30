import 'package:equatable/equatable.dart';
import 'package:meta/meta.dart';

import '../network/secure_transport_policy.dart';
import 'environment_config.dart';

/// Application-agnostic map of named service base URLs with HTTPS/WSS validation.
///
@immutable
class ServiceEndpointsConfig extends Equatable {
  /// Creates a [ServiceEndpointsConfig] from already normalized [services].
  const ServiceEndpointsConfig({
    required this.services,
  });

  /// Validates and normalizes all URLs in [services] according to transport rules.
  factory ServiceEndpointsConfig.create({
    required Map<String, String> services,
    bool? isDebugBuild,
    bool allowWebSocket = true,
  }) {
    final normalized = <String, String>{};
    final violations = <String>[];

    for (final entry in services.entries) {
      try {
        normalized[entry.key] = SecureTransportPolicy.validateUrl(
          entry.value,
          name: entry.key,
          isDebugBuild: isDebugBuild,
          allowWebSocket: allowWebSocket,
        );
      } on SecureTransportConfigurationException catch (e) {
        violations.add(e.message);
      }
    }

    if (violations.isNotEmpty) {
      throw PlatformConfigValidationException(
        List<String>.unmodifiable(violations),
      );
    }

    return ServiceEndpointsConfig(
      services: Map<String, String>.unmodifiable(normalized),
    );
  }

  /// Normalized base URLs keyed by logical service name.
  final Map<String, String> services;

  /// Returns the normalized base URL for [serviceName], throwing [ArgumentError] if absent.
  String urlFor(String serviceName) {
    final value = services[serviceName];
    if (value == null) {
      throw ArgumentError.value(serviceName, 'serviceName', 'Unknown service.');
    }
    return value;
  }

  /// Returns the normalized base URL for [serviceName] or `null` if absent.
  String? tryUrlFor(String serviceName) => services[serviceName];

  @override
  List<Object?> get props => [services];
}
