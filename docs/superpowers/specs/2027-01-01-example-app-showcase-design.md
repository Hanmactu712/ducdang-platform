# `ducdang_platform` Example App Showcase — Design

**Date:** 2027-01-01
**Status:** Approved by user ("ok, do it")

## Intent & Why

Turn `frontend/ducdang_platform/example` from an 82-line single-screen smoke demo into a comprehensive, interactive, offline-runnable visual catalog and living usage reference covering all 9 public barrels of `ducdang_platform`:
`core`, `design_system` (`components` + `layouts`), `security`, `auth`, `compliance_vn`, `payments`, `notifications`, `observability_firebase`, and `l10n`.

## Goals

- Visually illustrate and interactively exercise every public module, widget, view, layout, dialog, banner, and key non-visual utility in `ducdang_platform`.
- Stay 100% offline/sandboxed with zero Firebase credentials, backend servers, or network calls required.
- Reuse built-in `SandboxPaymentRepository`, `SandboxIapStoreAdapter`, `SandboxNotificationRepository`, and `SandboxNotificationLiveChannel`, plus a small example-local `SandboxAuthRepository` and `SandboxLocalAuthAdapter`.
- Drive the app shell with real `ThemeCubit`, `LocaleCubit`, `AdaptiveScaffold`, `PlatformRouterFactory` (`go_router`), `PlatformLogger`, `MonitoringFacade`, `RingBufferLogSink`, `RingBufferMonitoringSink`, `StartupPerformanceTracker`, and Web-safe `FirebaseCrashlyticsMonitoringSink`.
- Pass `dart format --output=none --set-exit-if-changed`, `flutter analyze --fatal-infos`, and `flutter test` inside `frontend/ducdang_platform/example`.

## Non-Goals

- Adding `android/`, `ios/`, or `web/` native runner scaffolding (keep `example/` lightweight as a published package example).
- Updating `.github/workflows/ci.yml` (out of scope for this request).
- Connecting to live Firebase, VNPay, SePay, Stripe, or GraphQL endpoints.

## Anti-Goals

- Crowding 9 destinations into Material 3's compact `NavigationBar` (use 5 top-level destinations in `AdaptiveScaffold` with tabbed/segmented sub-views and direct `go_router` routes to every module).
- Depending on unpublished/internal `lib/src/` imports — import only public barrel entrypoints (`package:ducdang_platform/ducdang_platform.dart` or scoped barrels).

## Constraints

- Dart `>=3.13.0 <4.0.0`, Flutter `>=3.47.0`.
- Follow `frontend/ducdang_platform/analysis_options.yaml` (`very_good_analysis`, `public_member_api_docs: true`, `prefer_const_constructors: true`, `avoid_print: true`).
- Explicit direct dependencies in `example/pubspec.yaml` for `flutter_bloc`, `go_router`, and `flutter_test` (dev).
- Keep `example/pubspec.lock` ignored via `.pubignore`; do not break `dart pub publish --dry-run`.

## Approaches Considered

1. **Interactive workbench (Chosen):** 5-destination `AdaptiveScaffold` + `PlatformRouterFactory` (`go_router`), with dedicated routes and live interactive playgrounds for all 9 barrels (including non-visual `core` utilities and full-screen view launchers). Best balance of discoverability, side-by-side variant inspection, and real-world wiring.
2. **Visual gallery only (Rejected):** Static snippets omit live demos for `core` utilities, state cubits, and real routing.
3. **Full end-to-end sample app (Rejected):** A single linear product flow hides alternate widget states (error/empty/loading, MoIT modes, MFA flows, order statuses).

## Architecture

Modular structure inside `frontend/ducdang_platform/example/lib/`:

- `main.dart` — Entry point wiring `ShowcaseServices`, `StartupPerformanceTracker`, `ThemeCubit`, `LocaleCubit`, `PlatformBlocObserver`, and `DucDangPlatformExampleApp`.
- `src/showcase_services.dart` — Shared sandbox service container (log/monitoring ring buffers, Crashlytics sink, vault, preferences, clipboard, media export, security services, auth/payment/notification sandbox adapters, compliance entity profile & policy provider).
- `src/sandbox/sandbox_auth_repository.dart` — In-memory `AuthRepository` + `SandboxLocalAuthAdapter` supporting sign-in, register, reset, verification toggle, TOTP/SMS MFA enrollment/challenge/unenroll, re-auth, provider linking, and pending deletion states.
- `src/app/showcase_shell.dart` — 5-destination `AdaptiveScaffold` shell with top bar theme toggle, EN/VI locale switcher, live `NotificationBell`, drawer `MoitLegalFooter` / rail `MoitCompactLegalEntry`, and route synchronization.
- `src/app/showcase_router.dart` — `PlatformRouterFactory` setup exposing direct routes for all 9 modules plus full-screen preview routes (Auth views, Legal Hub, Policy Disclosure, Checkout, Order Receipt, IAP Store, Notifications, Appearance, Canonical Layouts).
- `src/pages/overview_page.dart` — Live status dashboard, quick theme/locale controls, `StartupInteractiveMarker` demo, and module launcher grid covering all 9 barrels.
- `src/pages/design_system_page.dart` — Design tokens/palette/spacing/typography swatches, interactive gallery of all 11 `Platform*` widgets, all 5 canonical/adaptive layout demos, and embedded/full-screen `AppearanceSettingsView` + `SettingsSection`.
- `src/pages/core_page.dart` — Interactive playgrounds for Config (`EnvironmentConfig`, `ServiceEndpointsConfig`, `AuthBuildConfig`), Storage (`InMemorySecureStorageVault`, `TokenStorage`, `VaultKeyMigrationHelper`), Logging & PII (`PiiSanitizer`, `PlatformLogger`, `RingBufferLogSink`), Network contracts (`ProblemDetails`, `PagedResult`, `SseEvent`, `ClientPlatform`, `SecureTransportPolicy`, `TokenMetadata`), Routing (`RedirectSafetyPolicy`, `RouteParamValidator`, `DeferredDeepLinkStore`), State (`AsyncViewState`, `SafeCubit`, `CancellableOperationToken`), Utils (`Result`, `IdempotencyKey`, `Debouncer`, `TraceContextGenerator`, `ClockProvider`, `AppException`), Performance (`StartupPerformanceTracker`), Platform (`DefaultPlatformClipboardService`, `DefaultMediaExportService`), and Policy (`StoreCompliancePolicy`).
- `src/pages/security_page.dart` — Live `InactivityLockGate` demo (short configurable threshold + manual lock), `ScreenProtectionGate` toggle, `SecureUrlHelper` tester, `PlatformInputValidators` live form.
- `src/pages/auth_page.dart` — Session state switcher, `AuthGuardEvaluator` decision inspector, all 7 Auth views (inline preview + full-screen launch), and all 7 Auth widgets/dialogs/banners (`AuthProviderButtonStack`, `MfaFactorPicker`, `AccountLinkingSheet`, `ReauthDialog`, `SessionExpiredDialog`, `PendingDeletionBanner`, `SessionVerificationBanner`).
- `src/pages/compliance_page.dart` — 3-state `MoitComplianceMode` switcher, `MoitLegalFooter`, `MoitBadgeButton`, `MoitCompactLegalEntry`, `MoitConfigValidator` check, `LegalInformationHubView`, `PolicyDocumentCubit`, and all 7 `PolicyDisclosureView` documents (with store-safe mobile toggle).
- `src/pages/payments_page.dart` — `Money`/`MoneyText` interactive formatter, `OrderStatusBadge` gallery, `TermsConsentCheckbox`, `B2bInvoiceFields`, `DirectQrPaymentPanel`, `IapSubscriptionDisclosure`, `GatewayRedirectValidator` checker, and live sandbox flows (`CheckoutFlowView`, `OrderReviewStepView`, `PaymentInstructionsView`, `OrderHistoryView`, `OrderReceiptView`, `IapStoreView`).
- `src/pages/notifications_page.dart` — Live `UnreadCountCubit`, `NotificationCenterCubit`, `NotificationPreferencesCubit`, `ConnectedDevicesCubit`, `PushRegistrationCubit`, `NotificationBell`, `NotificationCenterPanel`, `NotificationCategoryTile`, `NotificationChannelSwitchRow`, `MandatoryCategoryBadge`, `NotificationPreferencesView`, `ConnectedDevicesView`, plus simulated push / polling fallback triggers.
- `src/pages/observability_page.dart` — Live `FirebaseCrashlyticsMonitoringSink` (Web-safe) + `RingBufferMonitoringSink` + `MonitoringFacade` + `PlatformNavigationObserver` + `PlatformBlocObserver` event & breadcrumb viewer with buttons to emit info/warning/error/breadcrumb events and inspect `PiiSanitizer` redaction.
- `src/widgets/showcase_section.dart` — Reusable compact header/section card helper keeping pages crisp and consistent.

## Verification

- `flutter pub get` in `frontend/ducdang_platform/example`
- `dart format --output=none --set-exit-if-changed frontend/ducdang_platform/example`
- `flutter analyze --fatal-infos` in `frontend/ducdang_platform/example`
- `flutter test` in `frontend/ducdang_platform/example` (widget smoke tests navigating through every module tab and key full-screen routes without overflow or exceptions, plus verifying `SandboxAuthRepository`, theme/locale switching, and MoIT mode toggling)
