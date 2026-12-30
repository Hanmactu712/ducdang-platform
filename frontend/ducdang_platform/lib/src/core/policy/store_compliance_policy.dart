/// Store-compliance policy gating commercial checkout UI and currency symbols.
///
class StoreCompliancePolicy {
  /// Creates a [StoreCompliancePolicy].
  const StoreCompliancePolicy({
    required this.isWebPlatform,
    this.billingMode,
  });

  /// Capability constant enabling Web checkout UI.
  static const String webCheckoutMode = 'WEB_CHECKOUT';

  /// Capability constant enforcing store-safe mobile companion mode.
  static const String companionSyncOnlyMode = 'COMPANION_SYNC_ONLY';

  /// Whether the app is currently running on Web.
  final bool isWebPlatform;

  /// Optional authoritative billing capability mode from backend.
  final String? billingMode;

  /// Returns `true` only on Web when [billingMode] is [webCheckoutMode].
  bool get allowCommercialCheckoutUi =>
      isWebPlatform && billingMode == webCheckoutMode;

  /// Returns `true` only when [allowCommercialCheckoutUi] is `true`.
  bool get allowCurrencySymbols => allowCommercialCheckoutUi;

  /// Returns `true` when running on mobile in companion-sync-only mode.
  bool get isStoreSafeMobile => !isWebPlatform;
}
