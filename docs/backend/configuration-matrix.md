# Configuration Matrix

> **Status**: Active · **Owner**: Platform / Architecture · **Last updated**: 2027-01-01 · **Related**: [Platform Index](/overview/architecture), [Runnable Samples](/samples/), `backend/samples/appsettings.Base.sample.json`

All core modules ship safe product-agnostic C# defaults—no external `appsettings.Base.json` is required to boot. See `backend/samples/appsettings.Base.sample.json` and the runnable `Sample.WriteHost` / `Sample.ReadHost` `appsettings.json` files for copy-ready templates.

| Section | Key Options | Neutral Default | Notes |
| --- | --- | --- | --- |
| `Platform` | `ServiceName`, `DatabaseSchema`, `ShutdownDrainTimeoutSeconds`, `DefaultMaxRequestBodyBytes` | `30s` drain, `1 MB` body | Service name matches `^[a-z][a-z0-9\-]{1,48}$` |
| `Platform:Wire` | `SyncVersionHeader`, `MinSyncVersionHeader`, `SourceServiceHeader`, `PartitionKeyHeader`, `CorrelationIdHeader`, `WebSocketRevokeChannel` | `X-Sync-Version`, `X-Min-Sync-Version`, `x-source-service`, `x-partition-key`, `X-Correlation-Id`, `ws:revoke` | Overridable via `PlatformHostProfile.WireConventions` |
| `Firebase` | `ProjectId`, `Authority`, `MetadataAddress`, `JwksCacheRefreshIntervalMinutes`, `JwksMaxStaleHours` | `60m` refresh, `24h` max stale | `ProjectId` is required in `Development`/`Staging`/`Production`; disable readiness ping offline with `IncludeFirebaseJwksHealthCheck = false` |
| `Authorization` | `AdminUserIds`, `AnonymousAllowList`, `CustomAuthSchemes` | Empty arrays | `KernelEndpointPolicyValidator` blocks unlisted `.AllowAnonymous()` routes; `Administrator` policy requires UID/Firebase UID in `AdminUserIds` |
| `GraphQL` | `MaxExecutionDepth`, `MaxOperationComplexity`, `DisableIntrospection` | Depth `10`, cost `250` | Introspection & IDE automatically disabled outside Dev/Test |
| `Observability:Logging` | `SinkFormat` (`ReadableConsole`, `CompactJson`, `RollingFile`), `RollingFilePath`, `RetainedFileCountLimit` | `ReadableConsole` (Dev) / `CompactJson` (Staging/Prod) | 100% redaction across all sink formats |
| `Observability:Metrics` | `ExportMode` (`Otlp`, `None`), `OtlpEndpoint`, `ExposeInternalScrapeEndpoint`, `InternalScrapePort`, `ScrapeAuthorizationPolicy` | `Otlp`, `/metrics` off | Fails `.ValidateOnStart()` if `/metrics` enabled with neither port nor policy; set `ExportMode=None` for offline runs |
| `Security:AntiCsrf` | `AuthenticationCookieNames`, `HeaderName`, `SecretCookieName`, `BootstrapEndpointPath` | `X-CSRF-Token` | Post-Step-9 / pre-Step-10 inside Step-6 RFC 7807 boundary (`403 CSRF_VALIDATION_FAILED`) |
| `Idempotency` | `LeaseTimeoutSeconds`, `CompletedTtlHours`, `MaxKeyLength`, `ActiveKeyVersion` | `60s`, `24h`, `128`, `v1` | Two-phase `Tx1` lease + `Tx2` atomic snapshot (`HttpIdempotencyMiddleware`) |
| `Storage` | `Provider` (`Local`, `S3`, `Firebase`), `StorageRoot`, `Namespace`, `MaxFileSizeBytes` | `Local`, `default`, `25 MB` | `{namespace}/active\|archive/{key}` layout |
| `Secrets` | `Provider` (`None`, `AwsSecretsManager`, `GcpSecretManager`), `GcpProjectId` | `None` | Plaintext literal secrets blocked outside Dev/Test; IAM/ADC used in cloud |
| `Messaging:Transport` | `Provider` (`Local`, `RabbitMq`), `BroadcastMode` (`NativeBroker`, `RedisPubSub`), `PreDeclareTopologyOnStartup` | `RabbitMq`, `NativeBroker`, `true` | Requires `ConnectionStrings:RabbitMq` or `Provider=Local` outside automated tests |
| `Accounting:VietnamEInvoice` | `Provider`, `SellerTaxCode`, `TemplateCode`, `InvoiceSeries`, `DefaultVatTier`, `FallbackUsdToVndRate`, `TaxTimeZone` | `Sandbox`, `1C26TAA`, `K26TAA`, `Ten`, `25500`, `Asia/Ho_Chi_Minh` | `TemplateCode`, `InvoiceSeries`, `DefaultVatTier` support audited live annual rollover |
| `Sample` *(samples only)* | `AutoCreateSchema`, `SeedInitialData`, `CloudAdapters:EnableAwsMessaging`, `CloudAdapters:EnableGcpMessaging` | `true`, `true`, `false`, `false` | Used strictly by `backend/samples/` for zero-config onboarding |
