# Runnable Samples

Both stacks include standalone reference sample projects that consume the unified packages directly.

## Backend Samples (`backend/samples/`)

- `Sample.Contracts` — Shared broker-agnostic events (`SampleOrderCreatedIEv1`, `SampleOrderRefundedIEv1`, `SampleInvoiceIssuedIEv1`, `SampleRuntimeConfigInvalidatedIEv1`), deterministic seed IDs, `SampleTopologyCatalog` (`ILogicalChannelCatalog` + `IPlatformTopologyCatalog`), and `SampleRuntimeConfigCatalog` / `SampleReadRuntimeConfigCatalog`.
- `Sample.WriteHost` (`HostRole.WriteOnly`, port `5101`) — Reference write host organized by capability (`Persistence/`, `Messaging/`, `Payments/`, `Accounting/`, `Workers/`, `CloudAdapters/`, `Endpoints/`), covering:
  - **Hosting**: `AddPlatformHost` / `UsePlatformHost` / `RunPlatformHostAsync`, FastEndpoints (`POST /api/v1/sample/ping`) + OpenAPI, `HttpIdempotencyMiddleware` + `EfCoreHttpIdempotencyStore` (`IdempotencyMode.RequiredTwoPhase`), `AddKernelEfCoreRuntimeConfig` + `MapKernelAdminConfigEndpoints`, `LocalFileStorageBackend` + `ContentSignatureValidator` + `BinaryRangeStream` downloads, `SseStream` (`BoundedSyncWaiter`), `KernelQueuedWorker`, `KernelPeriodicWorker`, `MapPlatformMetricsEndpoint()`, and standardized `/health/live` + `/health/ready`.
  - **Messaging**: `UseWolverineMessaging` with `UsePostgresqlEfCoreDurability()`, `PublishCataloged<TEvent>()`, `WolverineRuntimeConfigInvalidationDispatcher`, and `Local` (zero-Docker) or `RabbitMq` (Docker Compose) transport.
  - **Payments**: `GenericPaymentOrder`, `GenericLedgerAccount` (two-phase Hold/Settle), `SandboxPaymentAdapter`, `WebhookInboxDeduplicator`, `StripedAccountWriteGate`, and `IapReceiptBindingService`.
  - **Accounting.Vietnam**: `VietnamEInvoiceOptions`, `VietnamEInvoiceRuntimeConfigValidator`, `CachedBankTransferFxRateProvider`, `CorporateTaxCodeValidator`, `VietnamTaxRules`, `SandboxVietnamEInvoiceAdapter`, and `EfSampleAccountingAndEInvoiceStore`.
  - **Cloud Adapters (opt-in)**: Config-switched snippets in `CloudAdapters/SampleCloudAdapterExtensions.cs` for `Messaging.Aws`, `Messaging.Gcp`, `Secrets.Aws`, `Secrets.Gcp`, `Storage.S3`, and `Storage.Firebase`.
- `Sample.ReadHost` (`HostRole.ReadOnly`, port `5102`) — Reference read-only HotChocolate GraphQL host using `profile.UsePlatformReadGraphQl(...)`:
  - Consumer `/graphql` (`orders`, `orderById`, `invoices`, `invoiceByTransactionUuid`, `sampleService`) with cursor paging, filtering, sorting, and `onOrderUpdated` subscriptions (InMemory locally, Redis in Docker Compose).
  - Isolated admin `/graphql/admin` (`serviceInfo`, `configSections`, `auditLogs`) via `KernelAdminQueryHelpers`.
  - Bounded CSV/JSONL admin export (`GET /api/v1/admin/exports/audit-logs`) via `IKernelAdminObservationSource`.
  - Wolverine consumers (`SampleOrderCreatedConsumer`, `SampleOrderRefundedConsumer`, `SampleInvoiceIssuedConsumer`) keeping read projections synced.
  - Idempotent **initial data seeder** (`SampleReadDataSeeder`) populating 3 orders, 4 Vietnam e-invoices, and 3 admin audit entries on first boot (`Sample:SeedInitialData=true`).
- `Sample.E2E.Tests` — Contract isolation, XML doc, domain flow, and `WebApplicationFactory` host tests across both `Sample.WriteHost` and `Sample.ReadHost`.
- `docker-compose.yml` — Full local multi-container stack (`postgres`, `rabbitmq`, `redis`, `sample-writehost`, `sample-readhost`).
- `appsettings.Base.sample.json` — Sanitized reference configuration template.

### Module Coverage Matrix

| `DucDang.Platform` Module | Where Illustrated |
|---|---|
| `Primitives` | `Sample.Contracts` (`DeterministicGuid`, `IPartitionedIntegrationEvent`, `IRuntimeInvalidationEvent`, `IPlatformTopologyCatalog`, `IRuntimeConfigCatalog`) |
| `Hosting` | `Sample.WriteHost` & `Sample.ReadHost` (`AddPlatformHost`, `HostRole`, FastEndpoints, Idempotency, Runtime Config, Storage, Workers, Health, OTel/Serilog) |
| `Read.GraphQL` | `Sample.ReadHost/GraphQL/SampleReadGraphQlTypes.cs` & `Program.cs` (`UsePlatformReadGraphQl`, paging/filter/sort, admin helpers, subscriptions) |
| `Messaging` | `Sample.WriteHost/Messaging/SampleMessagingExtensions.cs` & `Sample.ReadHost/Consumers/SampleProjectionConsumers.cs` |
| `Payments` | `Sample.WriteHost/Payments/SamplePaymentsExtensions.cs` & `Endpoints/SampleWriteEndpoints.cs` |
| `Accounting.Vietnam` | `Sample.WriteHost/Accounting/SampleAccountingExtensions.cs` & `Persistence/SampleWriteDbContext.cs` |
| `Messaging.Aws` / `Messaging.Gcp` | `Sample.WriteHost/CloudAdapters/SampleCloudAdapterExtensions.cs` (opt-in config-switched) |
| `Secrets.Aws` / `Secrets.Gcp` | `Sample.WriteHost/CloudAdapters/SampleCloudAdapterExtensions.cs` (opt-in config-switched) |
| `Storage.S3` / `Storage.Firebase` | `Sample.WriteHost/CloudAdapters/SampleCloudAdapterExtensions.cs` (opt-in config-switched) |

### Run with Docker Compose (Full PostgreSQL + RabbitMQ + Redis stack)

```bash
docker compose -f backend/samples/docker-compose.yml up --build
```

- WriteHost: `http://localhost:5101` (`/health/live`, `/health/ready`, `/swagger`, `/api/v1/sample/...`)
- ReadHost: `http://localhost:5102` (`/health/live`, `/health/ready`, `/graphql`, `/graphql/admin`)
- RabbitMQ Management UI: `http://localhost:15672` (`guest` / `guest`)

### Run Zero-Docker (InMemory EF Core + Local Transport)

```bash
dotnet run --project backend/samples/Sample.WriteHost/Sample.WriteHost.csproj --urls http://localhost:5101
dotnet run --project backend/samples/Sample.ReadHost/Sample.ReadHost.csproj --urls http://localhost:5102
```

### Run Tests

```bash
dotnet test backend/samples/Sample.E2E.Tests/Sample.E2E.Tests.csproj -c Release
```

### Example Requests

```bash
# Create an order (requires Idempotency-Key)
curl -X POST http://localhost:5101/api/v1/sample/orders \
  -H "Content-Type: application/json" \
  -H "Idempotency-Key: order-demo-001" \
  -d '{"amount": 110000, "currency": "VND"}'

# Query seeded orders on ReadHost (in Development, GraphQL IDE is also available on GET /graphql)
# For API calls pass a valid JWT (or in Testing env with AddKernelTestAuthentication: Bearer fake-token-user-1 / fake-admin-token-1)
curl -X POST http://localhost:5102/graphql \
  -H "Content-Type: application/json" \
  -H "Authorization: Bearer <token>" \
  -d '{"query":"{ orders { totalCount nodes { orderNumber currency vndGrossAmount status } } }"}'

# Bounded admin CSV audit export (requires admin UID in Authorization:AdminUserIds and X-Admin-Reason header)
curl -G http://localhost:5102/api/v1/admin/exports/audit-logs \
  -H "Authorization: Bearer <admin-token>" \
  -H "X-Admin-Reason: Monthly audit check" \
  --data-urlencode "fromUtc=2026-12-01T00:00:00Z" \
  --data-urlencode "toUtc=2027-01-02T00:00:00Z" \
  --data-urlencode "format=csv"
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
