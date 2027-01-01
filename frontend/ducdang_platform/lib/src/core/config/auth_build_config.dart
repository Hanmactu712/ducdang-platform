import 'package:flutter/foundation.dart' show kDebugMode;

import 'environment_config.dart';

/// Build-time OAuth and Web Push configuration injected via `--dart-define`.
///
class AuthBuildConfig {
  /// Creates an [AuthBuildConfig].
  const AuthBuildConfig({
    required this.oauthServerClientId,
    this.webVapidKey,
  });

  /// Resolves build-time `--dart-define=OAUTH_SERVER_CLIENT_ID` and
  /// `--dart-define=FIREBASE_WEB_VAPID_KEY`.
  factory AuthBuildConfig.fromEnvironment({
    String? oauthServerClientIdOverride,
    String? webVapidKeyOverride,
    bool isDebugBuild = kDebugMode,
  }) {
    const envClientId = String.fromEnvironment('OAUTH_SERVER_CLIENT_ID');
    const envVapidKey = String.fromEnvironment('FIREBASE_WEB_VAPID_KEY');

    final resolvedClientId = (oauthServerClientIdOverride ?? envClientId)
        .trim();
    if (resolvedClientId.isEmpty && !isDebugBuild) {
      throw const PlatformConfigValidationException([
        'OAUTH_SERVER_CLIENT_ID --dart-define is required in non-debug builds.',
      ]);
    }

    final rawVapid = (webVapidKeyOverride ?? envVapidKey).trim();
    return AuthBuildConfig(
      oauthServerClientId: resolvedClientId,
      webVapidKey: rawVapid.isEmpty ? null : rawVapid,
    );
  }

  /// Configured Google OAuth Web server client ID (empty only in debug without override).
  final String oauthServerClientId;

  /// Optional Web push VAPID public key.
  final String? webVapidKey;
}
