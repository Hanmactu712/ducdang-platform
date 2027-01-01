import 'dart:async';

import 'package:flutter/foundation.dart' show kDebugMode, kIsWeb;
import 'package:flutter/services.dart';
import 'package:url_launcher/url_launcher.dart';

import '../../../core.dart';
import '../domain/security_domain.dart';

/// [ScreenProtectionService] backed by configurable method/event channels with
/// graceful no-op fallback on Web or unwired native hosts (`MissingPluginException`).
///
class MethodChannelScreenProtectionService implements ScreenProtectionService {
  /// Creates a [MethodChannelScreenProtectionService].
  MethodChannelScreenProtectionService({
    this.config = const ScreenProtectionConfig(),
    bool? isWebOverride,
  }) : _methodChannel = MethodChannel(config.methodChannelName),
       _eventChannel = EventChannel(config.eventChannelName),
       _isWeb = isWebOverride ?? kIsWeb;

  /// Active native channel name configuration.
  final ScreenProtectionConfig config;

  final MethodChannel _methodChannel;
  final EventChannel _eventChannel;
  final bool _isWeb;

  @override
  Future<void> setProtected({required bool enabled}) async {
    if (_isWeb) return;
    try {
      await _methodChannel.invokeMethod<void>(
        'setSecureScreen',
        <String, Object>{'enabled': enabled},
      );
    } on MissingPluginException {
      // Host platform does not register native screen-protection handlers.
    }
  }

  @override
  Stream<bool> get captureStateChanges {
    if (_isWeb) return const Stream<bool>.empty();
    try {
      return _eventChannel
          .receiveBroadcastStream()
          .map((event) => event == true)
          .handleError((Object _) {
            // Ignore MissingPluginException or unsupported capture listeners cleanly.
          });
    } on MissingPluginException {
      return const Stream<bool>.empty();
    }
  }
}

/// Wraps `url_launcher`, delegating URL safety validation to [RedirectSafetyPolicy]
/// or strict HTTPS host allow-lists (blocking `javascript:`/`data:` and cleartext HTTP in release).
///
class SecureUrlHelper {
  /// Creates a [SecureUrlHelper].
  const SecureUrlHelper({
    required this.safetyPolicy,
    this.isDebugBuild = kDebugMode,
  });

  /// Shared redirect safety policy instance.
  final RedirectSafetyPolicy safetyPolicy;

  /// Whether debug-mode relaxations apply.
  final bool isDebugBuild;

  /// Validates an external URL against scheme, userinfo, and optional [allowedHosts].
  Uri? validateExternalUrl(String? rawUrl, {Set<String>? allowedHosts}) {
    if (rawUrl == null) return null;
    final trimmed = rawUrl.trim();
    if (trimmed.isEmpty) return null;
    final uri = Uri.tryParse(trimmed);
    if (uri == null || !uri.hasScheme || uri.host.isEmpty) return null;
    final scheme = uri.scheme.toLowerCase();
    if (scheme == 'javascript' || scheme == 'data') return null;
    if (!isDebugBuild && scheme != 'https') return null;
    if (scheme != 'https' && scheme != 'http') return null;
    if (uri.userInfo.isNotEmpty) return null;
    if (allowedHosts != null &&
        !allowedHosts.any((h) => h.toLowerCase() == uri.host.toLowerCase())) {
      return null;
    }
    return uri;
  }

  /// Launches [rawUrl] externally only after [validateExternalUrl] passes.
  Future<bool> launchSafeExternalUrl(
    String? rawUrl, {
    Set<String>? allowedHosts,
  }) async {
    final uri = validateExternalUrl(rawUrl, allowedHosts: allowedHosts);
    if (uri == null) return false;
    return launchUrl(uri, mode: LaunchMode.externalApplication);
  }
}
