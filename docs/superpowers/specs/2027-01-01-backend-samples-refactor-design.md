# Backend Samples Refactor Design

Date: 2027-01-01
Status: Approved (Option 1 selected by user for cloud adapters)

## Intent & Why

Refactor `backend/samples/` (`Sample.Contracts`, `Sample.WriteHost`, `Sample.ReadHost`, `Sample.E2E.Tests`) into runnable, copy-ready reference implementations covering all 12 module folders of `backend/src/DucDang.Platform`, paired with a `backend/samples/docker-compose.yml` stack and initial seeded data for the read side — serving as the backend counterpart to `frontend/ducdang_platform/example`.

## Goals

- Cover all 12 modules in `backend/src/DucDang.Platform`:
  1. `Primitives` — `AggregateRoot`, `Entity`, `ValueObject`, `IStronglyTypedId`, `DeterministicGuid`, `Result`, `PagedResult`, `PlatformErrorCodes`, `ILogicalChannelCatalog` / `IPlatformTopologyCatalog`.
  2. `Hosting` — `AddPlatformHost` / `UsePlatformHost` / `RunPlatformHostAsync`, `HostRole` route governance, FastEndpoints + OpenAPI, `HttpIdempotencyMiddleware` + `EfCoreHttpIdempotencyStore`, `EfCoreAdminAuditWriter`, `EfCoreRuntimeConfigOverrideStore` + `MapKernelAdminConfigEndpoints` + `MapKernelAdminObservationEndpoints`, `LocalFileStorageBackend` + `ContentSignatureValidator`, `KernelPeriodicWorker`, `KernelQueuedWorker`, `BoundedSyncWaiter`, `KernelRateLimitingBuilder`, `Observability` (Serilog + OTel), `KernelDatabaseMigrationRunner` / `MigrateEfCoreWithAdvisoryLock`, `KernelDatabasePrivilegeGuard`, `TestAuthenticationHandler` / `Firebase` auth configuration.
  3. `Read.GraphQL` — `profile.UsePlatformReadGraphQl(...)` for consumer `/graphql` and admin `/graphql/admin`, cursor pagination (`UsePaging`), mutation-ban validation, `KernelAdminQueryHelpers`, `AdminConfigGraphQlTypes`, `AdminObservationGraphQlTypes`, optional Redis subscriptions.
  4. `Messaging` — `WolverineConventions.UseWolverineMessaging`, `PlatformTopologyRegistry`, `WolverineEfCoreTransactionalOutbox`, `WolverineEventBus`, `Local` transport (zero-Docker) and `RabbitMq` transport (Docker Compose), broadcast invalidation, event consumer syncing read projections.
  5. `Payments` — `GenericPaymentOrder`, `GenericLedgerAccount` (two-phase Hold/Settle/Release), `SandboxPaymentAdapter` (full/partial refund), `WebhookInboxDeduplicator`, `StripedAccountWriteGate`, `IapReceiptBindingService` + `InMemoryIapReceiptStore`.
  6. `Accounting.Vietnam` — `VietnamEInvoiceOptions`, `VietnamEInvoiceRuntimeConfigValidator`, `CachedBankTransferFxRateProvider`, `VietnamTaxRules`, `CorporateTaxCodeValidator`, `SandboxVietnamEInvoiceAdapter`, `AccountingEntry`, `EInvoiceRecord`, `EfSampleAccountingAndEInvoiceStore`.
  7. Opt-in cloud adapter modules (`Messaging.Aws`, `Messaging.Gcp`, `Secrets.Aws`, `Secrets.Gcp`, `Storage.S3`, `Storage.Firebase`) — config-switched stubs + commented registration snippets requiring zero cloud credentials.
- Support two runnable modes:
  - **Zero-Docker mode** (`InMemory` EF Core + `Messaging:Transport:Provider=Local` + `LocalFileStorageBackend`) for instant `dotnet run` and `dotnet test`.
  - **Docker Compose mode** (`PostgreSQL` + `RabbitMQ` + `Redis` + `sample-writehost` + `sample-readhost`) via `backend/samples/docker-compose.yml`.
- Seed initial sample data idempotently on `Sample.ReadHost` (orders, ledger/invoice projections, admin audit entries) so GraphQL queries return rich data immediately on first boot.
- Keep `Sample.Contracts` XML docs compiled and zero `Platform.*` dependencies.
- Eliminate duplicate `/health/live` and `/health/ready` mappings (already provided by `UsePlatformHost()` → `MapKernelHealthChecks()`).

## Non-Goals

- Running cloud emulators (LocalStack, GCP Pub/Sub emulator, Firebase emulator) in Docker Compose.
- Requiring external Firebase internet access for local/Docker readiness (`IncludeFirebaseJwksHealthCheck = false`).
- Adding new NuGet packages beyond what `backend/Directory.Packages.props` already pins.

## Approaches Considered

1. **Refactored 4-project two-mode sample + config-switched cloud snippets (Chosen)** — Keeps existing `Sample.Contracts`, `Sample.WriteHost`, `Sample.ReadHost`, `Sample.E2E.Tests` structure; adds capability folders, EF Core persistence + InMemory fallback, Docker Compose for Postgres/RabbitMQ/Redis, and config-switched cloud registration snippets. Fast, runnable offline, zero extra infrastructure.
2. **Full emulator Docker Compose (LocalStack + Firebase + PubSub)** — Closer to cloud runtime but heavy, slow, and fragile for onboarding.
3. **Many micro-sample projects** — Isolates features but fragments the adoption story and bloats solution maintenance.

## Design Summary

### `Sample.Contracts`
- `SampleContracts.cs`: `SampleOrderCreatedIEv1`, `SampleOrderRefundedIEv1`, `SampleInvoiceIssuedIEv1`, `SampleRuntimeConfigInvalidatedIEv1` (all `IPartitionedIntegrationEvent` or `IRuntimeInvalidationEvent`), shared DTOs (`SampleOrderProjectionDto`, `SampleInvoiceProjectionDto`, `SampleCatalogIds`), and `SampleTopologyCatalog` implementing both `ILogicalChannelCatalog` and `IPlatformTopologyCatalog` (for `PlatformTopologyRegistry.Current`).
- `SampleRuntimeConfigCatalog`: defines non-secret live-overridable fields (including `Accounting:VietnamEInvoice` template/series/VAT tier and sample feature flags).

### `Sample.WriteHost` (`HostRole.WriteOnly`)
Organized by capability folder:
- `Persistence/SampleWriteDbContext.cs` — `HttpIdempotencyRecords`, `AccountingEntries`, `EInvoiceRecords`, `AdminAuditEntries`, `ServiceConfigOverrides`, `ServiceConfigSectionStates`, `PaymentOrders`, `LedgerAccounts`, plus `EfSampleAccountingAndEInvoiceStore`, `EfSampleOrderStore`, and idempotent schema initialization helper (uses `MigrateEfCoreWithAdvisoryLock` in production/EF-migration workflows and optional dev/sample `EnsureCreatedAsync` when `Sample:AutoCreateSchema=true`).
- `Messaging/SampleMessagingExtensions.cs` — `PlatformTopologyRegistry.Current` wiring, `UseWolverineMessaging(...)`, `UsePostgresqlEfCoreDurability()`, `PublishCataloged<TEvent>()`, `WolverineRuntimeConfigInvalidationDispatcher` (or no-op fallback in unit/local mode).
- `Payments/SamplePaymentsExtensions.cs` — registers `IPaymentGatewayAdapter` (`SandboxPaymentAdapter`), `WebhookInboxDeduplicator`, `StripedAccountWriteGate`, `IIapReceiptStore`, `IapReceiptBindingService`.
- `Accounting/SampleAccountingExtensions.cs` — binds `VietnamEInvoiceOptions`, registers `VietnamEInvoiceRuntimeConfigValidator`, `IFxRateProvider` (`CachedBankTransferFxRateProvider`), `IVietnamEInvoiceProvider` (`SandboxVietnamEInvoiceAdapter`), `IAccountingEntryStore` & `IEInvoiceRecordStore`.
- `Workers/SampleWorkers.cs` — `SampleReconciliationPeriodicWorker` (`KernelPeriodicWorker`), `SampleReceiptJob` + `SampleReceiptQueuedWorker` (`KernelQueuedWorker<SampleReceiptJob>`).
- `CloudAdapters/SampleCloudAdapterExtensions.cs` — opt-in config-switched registration snippets for `Messaging.Aws`, `Messaging.Gcp`, `Secrets.Aws`, `Secrets.Gcp`, `Storage.S3`, and `Storage.Firebase`.
- `Endpoints/` — FastEndpoints / minimal write endpoints demonstrating:
  - `POST /api/v1/sample/orders` (with `IdempotencyMode.RequiredTwoPhase`, FX quote, VAT calculation, `GenericPaymentOrder`, `SandboxVietnamEInvoiceAdapter`, `AccountingEntry`, `EInvoiceRecord`, transactional outbox `SampleOrderCreatedIEv1` + `SampleInvoiceIssuedIEv1`, queued receipt job).
  - `POST /api/v1/sample/orders/{orderId}/refunds` (full/partial refund via `SandboxPaymentAdapter`, `GenericPaymentOrder.ApplyRefund`, reversal `AccountingEntry`, downward-adjustment e-invoice, `SampleOrderRefundedIEv1`).
  - `POST /api/v1/sample/ledger/holds` & `POST /api/v1/sample/ledger/holds/{holdId}/settle` (two-phase `GenericLedgerAccount` hold/settle).
  - `POST /api/v1/sample/webhooks/payments` (`WebhookInboxDeduplicator` exactly-once handling).
  - `POST /api/v1/sample/iap/bind` (`IapReceiptBindingService.BindOrVerifyAsync`).
  - `POST /api/v1/sample/files` & `GET /api/v1/sample/files/{**key}` (`EndpointRouteCategory.BinaryRangeStream`, `IFileStorage` + `ContentSignatureValidator`).
  - `GET /api/v1/sample/events` (`EndpointRouteCategory.SseStream` illustrating `BoundedSyncWaiter` / SSE).
  - `MapKernelAdminConfigEndpoints<SampleRuntimeConfigCatalog>(serviceName)`.
- `appsettings.json` & `appsettings.Development.json` — clean non-secret defaults for zero-Docker mode, `Firebase:ProjectId` placeholder, `Observability` settings, and commented cloud-adapter config sections.

### `Sample.ReadHost` (`HostRole.ReadOnly`)
Organized by capability folder:
- `Persistence/SampleReadDbContext.cs` — read projection tables (`SampleOrderProjection`, `SampleInvoiceProjection`, `AdminAuditEntry`, `ServiceConfigOverride`, `ServiceConfigSectionState`).
- `Persistence/SampleReadDataSeeder.cs` — idempotent `IHostedService` / startup seeder populating initial orders (with deterministic GUIDs, VAT/FX fields, statuses), invoices, and admin audit entries when the read store is empty (gated by `Sample:SeedInitialData`, default `true`).
- `Consumers/SampleProjectionConsumers.cs` — Wolverine handlers for `SampleOrderCreatedIEv1`, `SampleOrderRefundedIEv1`, `SampleInvoiceIssuedIEv1`, and `SampleRuntimeConfigInvalidatedIEv1` updating read projections idempotently.
- `GraphQL/SampleReadGraphQlTypes.cs` — HotChocolate read-only consumer query (`orders` with cursor paging/filtering/sorting, `orderById`, `invoices`, `sampleService`), admin query (`serviceInfo`, `auditLogs`, `configSections` via `KernelAdminQueryHelpers`), and optional subscription type (`onOrderUpdated`).
- `Exports/SampleAdminObservationSource.cs` — `IKernelAdminObservationSource` powering `MapKernelAdminObservationEndpoints(serviceName)` (`GET /api/v1/admin/exports/audit-logs`).
- `Program.cs` — `profile.UsePlatformReadGraphQl(...)` (`EnableGraphQl = true`, `EnableAdminGraphQl = true`, `EnableGraphQlSubscriptions` driven by `ConnectionStrings:Redis`), `UseWolverineMessaging`, `AddKernelEfCoreRuntimeConfig`, `IncludeFirebaseJwksHealthCheck = false`, no duplicate `/health/*` routes.

### Docker & Docs
- `backend/samples/Sample.WriteHost/Dockerfile` & `backend/samples/Sample.ReadHost/Dockerfile` — multi-stage .NET 10 SDK → ASP.NET runtime images building from `backend/` context.
- `backend/samples/docker-compose.yml` — `postgres`, `rabbitmq`, `redis`, `sample-writehost` (port `5101`), `sample-readhost` (port `5102`), healthchecks, dependency conditions, named volumes, env-based non-secret sample config.
- `docs/samples/index.md` — updated adoption guide, module coverage matrix, zero-Docker and Docker Compose run instructions, sample curl/GraphQL requests, and cloud-adapter opt-in reference.

### Verification
- `Sample.E2E.Tests` expanded with `WebApplicationFactory`-based tests verifying:
  - `Sample.Contracts` isolation and XML docs.
  - `Sample.WriteHost` orders (with idempotency replay & payload mismatch), refunds, ledger holds, webhook dedup, IAP binding, file upload/range download, and admin config validation.
  - `Sample.ReadHost` seeded GraphQL queries (`/graphql` consumer queries & `/graphql/admin` queries), mutation-ban check, and bounded admin audit export.
  - Health endpoints (`/health/live`, `/health/ready`) and `HostRole` route governance.
- Build and run `dotnet test backend/samples/Sample.E2E.Tests/Sample.E2E.Tests.csproj -c Release` and verify solution build cleanly with `TreatWarningsAsErrors=true`.
- Validate `docker-compose.yml` (via `docker compose config` if accessible outside sandbox, otherwise report clearly).
