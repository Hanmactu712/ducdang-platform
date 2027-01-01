# Runnable Samples

Both stacks include standalone reference sample projects that consume the unified packages directly.

## Backend Samples (`backend/samples/`)

- `Sample.Contracts` — Shared integration event & DTO contracts referencing `DucDang.Platform`.
- `Sample.WriteHost` — ASP.NET Core write host demonstrating `AddPlatformHost`, sandbox payments, and Vietnam e-invoicing.
- `Sample.ReadHost` — Read-only HotChocolate GraphQL host.
- `Sample.E2E.Tests` — End-to-end sample tests.
- `appsettings.Base.sample.json` — Sanitized reference configuration template.

```bash
dotnet test backend/samples/Sample.E2E.Tests/Sample.E2E.Tests.csproj -c Release
```

## Flutter Example (`frontend/ducdang_platform/example/`)

Interactive offline showcase (`DucDangPlatformExampleApp`) covering all 9 public barrels of `ducdang_platform`:

- **Overview** — Live status badges, `StartupInteractiveMarker`, theme/locale toggles, and module jump cards.
- **Design System (`design_system.dart`, `components.dart`, `layouts.dart`, `l10n.dart`)** — Design tokens, `ThemeCubit`/`LocaleCubit`, all 11 `Platform*` widgets, 5 adaptive/canonical layouts, and `AppearanceSettingsView`/`SettingsSection`.
- **Core (`core.dart`)** — Config/secret guard validator, `StoreCompliancePolicy`, `PiiSanitizer`, `RedirectSafetyPolicy`, `InMemorySecureStorageVault` + `VaultKeyMigrationHelper`, `PlatformClipboardService`, `MediaPayload`, `ProblemDetails`, `PagedResult`, `SseEvent`, `IdempotencyKey`, `TraceContextGenerator`, `Debouncer`, `Result`, and `StartupPerformanceTracker`.
- **Security (`security.dart`)** — `InactivityLockGate`, `ScreenProtectionGate`, `SecureUrlHelper`, and `PlatformInputValidators`.
- **Auth (`auth.dart`)** — Sandbox `AuthRepository`, session state simulator, `AuthGuardEvaluator` matrix, all 7 Auth/MFA views, and all 7 widgets/banners/sheets/dialogs.
- **Compliance VN (`compliance_vn.dart`)** — 3-state `MoitLegalFooter`, `MoitConfigValidator`, `MoitBadgeButton`, `MoitCompactLegalEntry`, `LegalInformationHubView`, `PolicyDocumentCubit`, and all 7 `PolicyDisclosureView` documents.
- **Payments (`payments.dart`)** — Exact integer `Money`/`MoneyText`, `OrderStatusBadge` gallery, `DirectQrPaymentPanel`, `B2bInvoiceFields`, `TermsConsentCheckbox`, `IapSubscriptionDisclosure`, `GatewayRedirectValidator`, and sandbox checkout/orders/receipt/IAP views.
- **Notifications (`notifications.dart`)** — Live channel event simulator, polling-fallback demo, `NotificationBell`, `NotificationCenterPanel`, `MandatoryCategoryBadge`, `NotificationPreferencesView`, and `ConnectedDevicesView`.
- **Observability (`observability_firebase.dart`)** — Web-safe `FirebaseCrashlyticsMonitoringSink`, `MonitoringFacade`, `RingBufferMonitoringSink`, `RingBufferLogSink`, `PlatformNavigationObserver`, and `PlatformBlocObserver`.

```bash
cd frontend/ducdang_platform/example
flutter pub get
flutter analyze --fatal-infos
flutter test
flutter run
```
