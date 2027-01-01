# `ducdang_platform` Example App Showcase Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Expand `frontend/ducdang_platform/example` into a runnable, offline-sandboxed interactive showcase covering all 9 public barrels of `ducdang_platform`.

**Architecture:** A 5-destination `AdaptiveScaffold` shell wired to `PlatformRouterFactory` (`go_router`), `ThemeCubit`, `LocaleCubit`, and a shared `ShowcaseServices` container backed by built-in sandbox payment/notification adapters plus an example-local `SandboxAuthRepository`. Nine module pages (grouped into 5 top-level nav tabs with segmented sub-views and direct `go_router` routes) illustrate every widget, view, layout, and key non-visual utility.

**Tech Stack:** Dart `>=3.13.0`, Flutter `>=3.47.0`, `ducdang_platform`, `flutter_bloc`, `go_router`, `material_ui`, `cupertino_ui`, `flutter_localizations`, `flutter_test`.

**Spec:** `docs/superpowers/specs/2027-01-01-example-app-showcase-design.md`

## Global Constraints

- Import only public barrel entrypoints from `package:ducdang_platform/*` (no `lib/src/` imports).
- Follow `frontend/ducdang_platform/analysis_options.yaml` (`very_good_analysis`, `public_member_api_docs: true`, `prefer_const_constructors: true`, `avoid_print: true`).
- Zero external network calls or Firebase initialization required; keep everything runnable offline/sandboxed.
- Keep `example/pubspec.lock` ignored; do not add native runner folders (`android/`, `ios/`, `web/`).
- No changes to `.github/workflows/ci.yml`.

## Review Focus

- Overflow/layout exceptions on compact (`390x844`), medium (`800x1024`), and expanded/large (`1440x900`) viewports inside `AdaptiveScaffold` and canonical layout demos.
- `DucDangPlatformLocalizations` switching dynamically between English (`en`) and Vietnamese (`vi`) via `LocaleCubit`, and theme switching between light/dark via `ThemeCubit`.
- `MoitLegalFooter` / `MoitConfigValidator` handling all 3 `MoitComplianceMode` values (`notRequired`, `pendingReview`, `approved`) cleanly without throwing unhandled exceptions.
- `InactivityLockGate` short demo timeout and `SandboxAuthRepository` MFA flows executing safely without leaking timers or calling `emit` after close.
- Full-screen sub-routes (Auth views, Legal Hub, Policy Disclosure, Checkout, Order Receipt, IAP Store, Appearance, Layout previews) popping cleanly back to the originating module tab.

---

### Task 1: Dependencies, Analysis Config, Sandbox Auth & Core Services

**Files:**
- Modify: `frontend/ducdang_platform/example/pubspec.yaml`
- Create: `frontend/ducdang_platform/example/analysis_options.yaml`
- Create: `frontend/ducdang_platform/example/lib/src/sandbox/sandbox_auth_repository.dart`
- Create: `frontend/ducdang_platform/example/lib/src/showcase_services.dart`
- Create: `frontend/ducdang_platform/example/lib/src/widgets/showcase_section.dart`

- [ ] **Step 1:** Update `example/pubspec.yaml` to add `flutter_bloc: ^9.1.1`, `go_router: ^18.2.1`, and dev dependency `flutter_test` (sdk) + `very_good_analysis: ^11.1.0` (matching `ducdang_platform/pubspec.yaml`).
- [ ] **Step 2:** Create `example/analysis_options.yaml` inheriting `../../analysis_options.yaml` so the example follows identical lint rules.
- [ ] **Step 3:** Implement `SandboxAuthRepository` and `SandboxLocalAuthAdapter` in `src/sandbox/sandbox_auth_repository.dart` (supporting full `AuthRepository` contract in memory with PII masking and deterministic TOTP code `'123456'`).
- [ ] **Step 4:** Implement `ShowcaseServices` holding shared sandbox repositories, `ThemeCubit`, `LocaleCubit`, `AuthCubit`, `MfaCubit`, `CheckoutCubit`, `IapCubit`, `OrderTrackingCubit`, `UnreadCountCubit`, `NotificationCenterCubit`, `NotificationPreferencesCubit`, `ConnectedDevicesCubit`, `PushRegistrationCubit`, `PolicyDocumentCubit`, `RingBufferLogSink`, `RingBufferMonitoringSink`, `FirebaseCrashlyticsMonitoringSink(isWebOverride: true)`, `MonitoringFacade`, `PlatformLogger`, `InMemorySecureStorageVault`, `StartupPerformanceTracker`, `DefaultPlatformClipboardService`, `DefaultMediaExportService`, `MethodChannelScreenProtectionService`, `SecureUrlHelper`, `RedirectSafetyPolicy`, `InMemoryDeferredDeepLinkStore`, and `LegalEntityProfile`.
- [ ] **Step 5:** Implement reusable `ShowcaseSection` and `ShowcaseDemoTile` widgets in `src/widgets/showcase_section.dart`.

### Task 2: App Shell, Router & Overview Page

**Files:**
- Create: `frontend/ducdang_platform/example/lib/src/app/showcase_router.dart`
- Create: `frontend/ducdang_platform/example/lib/src/app/showcase_shell.dart`
- Create: `frontend/ducdang_platform/example/lib/src/pages/overview_page.dart`
- Modify: `frontend/ducdang_platform/example/lib/main.dart`

- [ ] **Step 1:** Build `showcase_router.dart` using `PlatformRouterFactory.create` with routes for `/overview`, `/design`, `/core`, `/security`, `/auth`, `/compliance`, `/payments`, `/notifications`, `/observability`, plus full-screen preview routes (`/preview/auth/*`, `/preview/legal`, `/preview/legal/:type`, `/preview/layout/*`, `/preview/appearance`, `/preview/checkout`, `/preview/iap`, `/preview/orders`, `/preview/receipt`, `/preview/notifications`, `/preview/devices`).
- [ ] **Step 2:** Build `showcase_shell.dart` using 5-destination `AdaptiveScaffold` (Home, Design, Core & Sec, Auth & Legal, Commerce) with theme toggle, EN/VI locale toggle, live `NotificationBell`, drawer `MoitLegalFooter` / rail `MoitCompactLegalEntry`.
- [ ] **Step 3:** Build `overview_page.dart` with `StartupInteractiveMarker`, live theme/locale controls, active session/unread/log KPI cards, and jump cards to all 9 modules.
- [ ] **Step 4:** Wire `main.dart` with `MultiBlocProvider`, `PlatformBlocObserver`, `MaterialApp.router`, `ThemeFactory`, and `DucDangPlatformLocalizations`.

### Task 3: Design System, Core Utilities & Security Pages

**Files:**
- Create: `frontend/ducdang_platform/example/lib/src/pages/design_system_page.dart`
- Create: `frontend/ducdang_platform/example/lib/src/pages/core_page.dart`
- Create: `frontend/ducdang_platform/example/lib/src/pages/security_page.dart`

- [ ] **Step 1:** Build `design_system_page.dart` covering `PlatformColors`, `PlatformSpacing`, `PlatformRadii`, `PlatformFonts`, `PlatformStatusColors`, all 11 `Platform*` widgets with interactive state controls, all 5 canonical/adaptive layouts (`ResponsiveLayoutBuilder`, `CanonicalConstrainedFeed`, `CanonicalListDetailLayout`, `CanonicalSplitAuthLayout`, `CanonicalThreePaneCanvas`) with inline + full-screen launch buttons, and `AppearanceSettingsView` + `SettingsSection`.
- [ ] **Step 2:** Build `core_page.dart` with interactive demos for Config, Storage/Vault + Migration, Logging/`PiiSanitizer`, Network Contracts (`ProblemDetails`, `PagedResult`, `SseEvent`, `ClientPlatform`, `SecureTransportPolicy`, `TokenMetadata`), Routing (`RedirectSafetyPolicy`, `RouteParamValidator`, `DeferredDeepLinkStore`), State (`AsyncViewState`, `SafeCubit`, `CancellableOperationToken`), Utils (`Result`, `IdempotencyKey`, `Debouncer`, `TraceContextGenerator`, `ClockProvider`, `AppException`), Performance (`StartupPerformanceTracker`), Platform (`PlatformClipboardService`, `MediaExportService`), and Policy (`StoreCompliancePolicy`).
- [ ] **Step 3:** Build `security_page.dart` with live `InactivityLockGate` (demo 5-second idle timer + manual lock), `ScreenProtectionGate` toggle, `SecureUrlHelper` URL checker, and `PlatformInputValidators` live form.

### Task 4: Auth & Compliance VN Pages

**Files:**
- Create: `frontend/ducdang_platform/example/lib/src/pages/auth_page.dart`
- Create: `frontend/ducdang_platform/example/lib/src/pages/compliance_page.dart`

- [ ] **Step 1:** Build `auth_page.dart` with session state simulator, `AuthGuardEvaluator` route matrix tester, inline/full-screen launchers for all 7 Auth views (`LoginView`, `RegisterView`, `PasswordResetView`, `EmailVerificationGateView`, `MfaChallengeView`, `MfaEnrollmentView`, `MfaManagementView`), and live demos for all 7 Auth widgets (`AuthProviderButtonStack`, `MfaFactorPicker`, `AccountLinkingSheet`, `ReauthDialog`, `SessionExpiredDialog`, `PendingDeletionBanner`, `SessionVerificationBanner`).
- [ ] **Step 2:** Build `compliance_page.dart` with 3-state `MoitComplianceMode` switcher, `MoitConfigValidator` live validation output, `MoitLegalFooter`, `MoitBadgeButton`, `MoitCompactLegalEntry`, `LegalInformationHubView` launcher, `PolicyDocumentCubit` + store-safe toggle, and all 7 `PolicyDisclosureView` document launchers.

### Task 5: Payments, Notifications & Observability Pages

**Files:**
- Create: `frontend/ducdang_platform/example/lib/src/pages/payments_page.dart`
- Create: `frontend/ducdang_platform/example/lib/src/pages/notifications_page.dart`
- Create: `frontend/ducdang_platform/example/lib/src/pages/observability_page.dart`

- [ ] **Step 1:** Build `payments_page.dart` with interactive `Money`/`MoneyText` formatter, all `OrderStatusBadge` states, `TermsConsentCheckbox`, `B2bInvoiceFields`, `DirectQrPaymentPanel`, `IapSubscriptionDisclosure`, `GatewayRedirectValidator` checker, and live sandbox flows (`CheckoutFlowView`, `OrderReviewStepView`, `PaymentInstructionsView`, `OrderHistoryView`, `OrderReceiptView`, `IapStoreView`).
- [ ] **Step 2:** Build `notifications_page.dart` with simulated live push / polling-fallback controls, `NotificationBell`, `NotificationCenterPanel`, `NotificationCategoryTile`, `NotificationChannelSwitchRow`, `MandatoryCategoryBadge`, `NotificationPreferencesView`, and `ConnectedDevicesView`.
- [ ] **Step 3:** Build `observability_page.dart` with `FirebaseCrashlyticsMonitoringSink` (Web-safe) + `RingBufferMonitoringSink` + `RingBufferLogSink` + `MonitoringFacade` live event & breadcrumb stream, buttons to emit events/errors with PII redaction preview, and navigation observer log viewer.

### Task 6: Tests, Docs Update & Verification

**Files:**
- Create: `frontend/ducdang_platform/example/test/example_app_test.dart`
- Modify: `docs/samples/index.md`

- [ ] **Step 1:** Write widget tests in `example/test/example_app_test.dart` verifying app boot, navigation across all 5 shell tabs and all 9 module pages without exceptions/overflow on compact (`390x844`) and desktop (`1440x900`) viewports, EN/VI locale toggle, light/dark theme toggle, 3-state MoIT mode toggle, and `SandboxAuthRepository` sign-in + MFA flow.
- [ ] **Step 2:** Update `docs/samples/index.md` to reflect the expanded showcase example app and test command.
- [ ] **Step 3:** Run `flutter pub get`, `dart format --output=none --set-exit-if-changed .`, `flutter analyze --fatal-infos`, and `flutter test` inside `frontend/ducdang_platform/example`. Fix any issues found until all pass cleanly.
