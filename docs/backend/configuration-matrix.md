# Configuration Matrix

> **Status**: Active · **Owner**: Platform / Architecture · **Last updated**: 2026-12-20 · **Related**: [Platform Index](/overview/architecture), `shared/config/appsettings.Base.json`, `FR-059-02`, `FR-059-07`, `FR-059-10`

All core modules use neutral defaults in `shared/config/appsettings.Base.json` with `.ValidateOnStart()` enforcement and zero secret leaks in error messages.

| Section | Key Options | Neutral Default | Notes |
| --- | --- | --- | --- |
| `Platform` | `ServiceName`, `DatabaseSchema`, `ShutdownDrainTimeoutSeconds`, `DefaultMaxRequestBodyBytes` | `30s` drain, `1 MB` body | Service name matches `^[a-z][a-z0-9\-]{1,48}$` |
| `Platform:Wire` | `SyncVersionHeader`, `MinSyncVersionHeader`, `SourceServiceHeader`, `PartitionKeyHeader`, `CorrelationIdHeader`, `WebSocketRevokeChannel` | `X-Sync-Version`, `X-Min-Sync-Version`, `x-source-service`, `x-partition-key`, `X-Correlation-Id`, `ws:revoke` | `PlatformWireConventions` overrides to `X-Platform-*` / `x-platform-*` / `platform:ws:revoke` |
| `Observability:Logging` | `Mode` (`ReadableConsole`, `CompactJson`, `RollingFile`), `FilePath`, `RetainedFileCountLimit` | `ReadableConsole` (Dev) / `CompactJson` (Staging/Prod) | 100% redaction across all modes |
| `Observability:Metrics` | `EnableOtlpExporter`, `ExposeInternalScrapeEndpoint`, `InternalScrapePort`, `ScrapeAuthorizationPolicy` | OTLP on, `/metrics` off | Fails `.ValidateOnStart()` if `/metrics` enabled with neither port nor policy |
| `Security:AntiCsrf` | `AuthenticationCookieNames`, `HeaderName`, `SecretCookieName`, `BootstrapEndpointPath` | `X-CSRF-Token` | Post-Step-9 / pre-Step-10 inside Step-6 RFC 7807 boundary (`403 CSRF_VALIDATION_FAILED`) |
| `Idempotency` | `LeaseTimeoutSeconds`, `CompletedTtlHours` | `60s`, `24h` | Two-phase `Tx1` lease + `Tx2` atomic snapshot |
| `Storage` | `Provider` (`Local`, `S3`, `Firebase`), `RootPath` / bucket | `Local` | `{namespace}/active\|archive/{key}` layout |
| `Secrets` | `AllowDevelopmentFallbacks`, refresh interval | `5m` refresh, LKG fallback | Plaintext literal secrets blocked in Staging/Production |
| `Messaging:Transport` | `Provider` (`Local`, `RabbitMq`, `GcpPubSub`, `AwsSnsSqs`), `BroadcastMode` | `Local` / `RabbitMq` | Canonical `<= 262,144` byte UTF-8 JSON |
| `Accounting:VietnamEInvoice` | `Provider`, `SellerTaxCode`, `TemplateCode`, `InvoiceSeries`, `DefaultVatTier`, `FallbackUsdToVndRate`, `TaxTimeZone` | `Sandbox`, `Asia/Ho_Chi_Minh`, `7` day cutoff | `TemplateCode`, `InvoiceSeries`, `DefaultVatTier` support audited live annual rollover |
