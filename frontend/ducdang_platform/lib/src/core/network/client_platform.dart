/// Canonical `X-Client-Platform` header values identifying client capabilities.
///
abstract final class ClientPlatform {
  /// Web client supporting checkout UI and full commerce flows.
  static const String webCheckout = 'WEB_CHECKOUT';

  /// Mobile store-safe companion mode omitting external Web checkout steering.
  static const String companionSyncOnly = 'COMPANION_SYNC_ONLY';

  /// Resolves the default `X-Client-Platform` header value for the runtime platform.
  static String resolve({required bool isWeb}) =>
      isWeb ? webCheckout : companionSyncOnly;
}
