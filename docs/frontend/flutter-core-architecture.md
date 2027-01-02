# Core Flutter Platform Architecture

> **Status**: Active · **Owner**: Platform / Frontend · **Last updated**: 2027-01-01 · **Related**: [ADR-061-01](/architecture/adrs/ADR-061-01-core-flutter-platform), [Compatibility Matrix](/overview/compatibility)

The reusable Flutter platform lives in a single tri-platform (`android`, `ios`, `web`), MIT-licensed package at `frontend/ducdang_platform/` targeting **Dart `>=3.13.0 <4.0.0`** and **Flutter `>=3.47.0`**. It consolidates 8 opt-in Clean Architecture capabilities behind capability-scoped barrel entrypoints so consuming apps can import either the umbrella barrel or only the modules they need.

## Public Barrel Entrypoints

| Barrel | Purpose |
| --- | --- |
| `package:ducdang_platform/ducdang_platform.dart` | Umbrella barrel re-exporting all 8 capabilities and `l10n.dart`. |
| `package:ducdang_platform/core.dart` | Config/secret guards, vault & storage, Dio/GraphQL networking, logging/tracing/monitoring, `go_router` factory, `SafeCubit`/`SafeBloc`/`AsyncViewState`, `ClockProvider`, `Result`, `PlatformClipboardService`, `MediaExportService`, `StoreCompliancePolicy`, and startup performance trackers. |
| `package:ducdang_platform/design_system.dart` | Material 3 tokens, `BrandThemeConfig`, `ThemeFactory`, `ThemeCubit`, `LocaleCubit`, `AppearanceSettingsView`, plus re-exports of `components.dart` and `layouts.dart`. |
| `package:ducdang_platform/components.dart` | Accessible `Platform*` widgets (`PlatformButton`, `PlatformCard`, `PlatformTextField`, `PlatformBanner`, `PlatformSnackBar`, `PlatformStatusBadge`, `PlatformAsyncStateView`, `PlatformEmptyState`, `PlatformCopyableCodeRow`, `PlatformQrTile`, `PlatformSystemFallbackView`). |
| `package:ducdang_platform/layouts.dart` | Responsive breakpoints, `AdaptiveScaffold`, `ResponsiveLayoutBuilder`, and canonical constrained/split/list-detail/three-pane layouts. |
| `package:ducdang_platform/security.dart` | `InactivityLockGate`, `ScreenProtectionConfig`/`Service`/`Gate`, `SecureUrlHelper`, `PlatformInputValidators`, plus re-exports of clipboard & media export APIs from `core.dart`. |
| `package:ducdang_platform/auth.dart` | Firebase Auth datasource, single-flight `TokenRefreshCoordinator`, `AuthGuardEvaluator`, `AuthCubit`, `MfaCubit`, auth/MFA views, widgets, and `AuthRouteModule`. |
| `package:ducdang_platform/compliance_vn.dart` | 3-state MoIT compliance entities & validator, bundled/remote CMS policy providers, `MoitLegalFooter`, `MoitBadgeButton` (self-hosted `moit_badge.png`), Legal Hub, 7 disclosure views, and `ComplianceRouteModule`. |
| `package:ducdang_platform/payments.dart` | Exact integer `Money`, `VnPayGatewayAdapter`, `SePayGatewayAdapter`, `StripeGatewayAdapter`, sandbox adapters, conditional mobile IAP adapter, checkout/IAP/tracking cubits, views, `B2bInvoiceFields`, and `PaymentsRouteModule`. |
| `package:ducdang_platform/notifications.dart` | Transport-agnostic `NotificationLiveChannel`, unread/center/preferences/devices/push cubits, views, `NotificationsRouteModule`, sandbox adapters, and FCM Web service worker template. |
| `package:ducdang_platform/observability_firebase.dart` | Web-safe opt-in `FirebaseCrashlyticsMonitoringSink` backed by conditional `dart.library.io` `CrashlyticsDelegate` exports. |
| `package:ducdang_platform/l10n.dart` | Committed EN/VI `DucDangPlatformLocalizations` (`synthetic-package: false`) and safe English fallback helper `resolveDucDangPlatformLocalizations`. |

## Internal Capability Dependency DAG

```mermaid
flowchart TD
    Umbrella["ducdang_platform.dart"]
    Core["core.dart"]
    L10n["l10n.dart"]
    Crash["observability_firebase.dart"]
    DS["design_system.dart"]
    Comp["components.dart"]
    Lay["layouts.dart"]
    Sec["security.dart"]
    Auth["auth.dart"]
    Moit["compliance_vn.dart"]
    Notif["notifications.dart"]
    Pay["payments.dart"]

    Umbrella --> Core
    Umbrella --> L10n
    Umbrella --> Crash
    Umbrella --> DS
    Umbrella --> Sec
    Umbrella --> Auth
    Umbrella --> Moit
    Umbrella --> Notif
    Umbrella --> Pay

    DS --> Core
    DS --> Comp
    DS --> Lay
    Crash --> Core
    Sec --> Core
    Sec --> Comp
    Auth --> Core
    Auth --> Comp
    Moit --> Core
    Notif --> Core
    Pay --> Core
    Pay --> Comp
    Pay --> Moit
```

## Key Architectural Rules & Platform Mechanics

- **Standalone UI packages**: UI widgets and themes import `package:material_ui/material_ui.dart` (`^1.14.0`) and `package:cupertino_ui/cupertino_ui.dart` (`^1.1.8`) rather than legacy SDK `flutter/material.dart` or `flutter/cupertino.dart` barrels.
- **Barrel-only public API & layer purity**: Enforced automatically by `frontend/ducdang_platform/test/architecture/layer_boundary_test.dart`:
  - Files under `/domain/` must not import UI packages (`material_ui`, `cupertino_ui`, `flutter/material.dart`, `flutter/cupertino.dart`, `flutter/widgets.dart`) or `/data/`.
  - Files under `/presentation/` must not import `/data/`.
  - `firebase_crashlytics` may only be imported inside `lib/src/observability_firebase/firebase_crashlytics_delegate_io.dart`.
  - `in_app_purchase` may only be imported inside `lib/src/payments/data/iap/store_kit_play_iap_adapter_io.dart`.
  - Zero legacy `package:platform_*` / `package:app_*` imports and zero pruned dependencies (`firebase_core`, `google_sign_in`, `flutter_facebook_auth`, `firebase_messaging`, `flutter_local_notifications`, `local_auth`, `flutter_form_builder`, `form_builder_validators`, `graphql_flutter`, `super_clipboard`).
- **Conditional cross-platform exports**:
  - Crashlytics: `firebase_crashlytics_delegate.dart` routes `dart.library.io` to `firebase_crashlytics_delegate_io.dart` and Web/other targets to `firebase_crashlytics_delegate_stub.dart`.
  - Mobile IAP: `store_kit_play_iap_adapter.dart` routes `dart.library.io` to `store_kit_play_iap_adapter_io.dart` and Web/other targets to `store_kit_play_iap_adapter_stub.dart`.
  - Media sharing: `media_export_service_impl.dart` routes `dart.library.js_interop` to `platform_share_web.dart` (Web Share API with clipboard/download fallback via `file_saver`), `dart.library.io` to `platform_share_io.dart` (`share_plus`), and other targets to `platform_share_stub.dart`.
- **White-label customization**: Host apps inject `BrandThemeConfig` into `ThemeFactory` (`ThemeCubit` + `LocaleCubit` for `en`/`vi`) without forking package code. Default tokens live in `PlatformColors`, `PlatformSemanticColors`, `PlatformSpacing`, `PlatformRadii`, `MotionTokens`, and `PlatformFonts` (`Roboto` / `monospace`).
- **Committed localizations with safe fallback**: `DucDangPlatformLocalizations` is committed directly under `lib/l10n/` (`synthetic-package: false`). Omitting `DucDangPlatformLocalizations.delegate` or running an unsupported locale safely falls back to English inside platform widgets via `resolveDucDangPlatformLocalizations(context)`.
- **Minimal runnable example**: `frontend/ducdang_platform/example/` demonstrates theming, EN/VI localization wiring, `PlatformCard`/`PlatformButton`/`PlatformSnackBar`, exact integer `Money`/`MoneyText`, and Web-safe `FirebaseCrashlyticsMonitoringSink`.

## Verification Gates

- `flutter analyze --fatal-infos` (using `very_good_analysis: ^11.1.0` rules in `frontend/ducdang_platform/analysis_options.yaml`)
- `dart format --output=none --set-exit-if-changed frontend/ducdang_platform`
- `flutter test --coverage` + `node scripts/check-frontend-coverage.mjs --lcov frontend/ducdang_platform/coverage/lcov.info --threshold 80` (excludes generated `*_localizations*.dart` and `*.g.dart` files)
- `node scripts/check-isolation.mjs` (scans for forbidden legacy brand identifiers, internal trace comments, and literal secrets)
- `dart pub publish --dry-run`
- `node scripts/smoke-test-frontend.mjs --package-dir frontend/ducdang_platform --mode both` (verifies clean external consumer installation in both `path` and `git` modes, including English fallback and Vietnamese delegate rendering)
