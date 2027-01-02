# Observability (Logs, Tracing & Metrics)

> **Status**: Active · **Owner**: Platform / Architecture · **Last updated**: 2027-01-01 · **Related**: [Platform Index](/overview/architecture), [Runnable Samples](/samples/)

## Structured Logging (`Observability:Logging` / `PlatformLoggingOptions`)

Select the sink format via `Observability:Logging:SinkFormat`:

- **`ReadableConsole`**: Human-readable local developer output (used by sample `appsettings.Development.json`).
- **`CompactJson`**: Cloud-native CLEF JSON output via `Serilog.Formatting.Compact` (default for Staging/Production and sample `appsettings.json`).
- **`RollingFile`**: Local/on-prem bounded rolling file sink via `Serilog.Sinks.File` (`RollingFilePath`, `RetainedFileCountLimit`).
- **100% Redaction**: `RedactingSerilogEnricherAndPolicy` masks tokens, cookies, API keys, passwords, connection strings, and raw personal identifiers across **every** sink mode.

## Distributed Tracing

- W3C `traceparent` propagation through `CorrelationIdMiddleware` (HTTP + messaging).
- `RedactingActivityProcessor` sanitizes outbound span attributes before export.
- Background workers (`KernelQueuedWorker`, `KernelPeriodicWorker`) automatically propagate correlation and `Activity` context (see `backend/samples/Sample.WriteHost/Workers/SampleWorkers.cs`).

## OTLP-First Metrics (`Observability:Metrics` / `PlatformMetricsOptions`)

- `PlatformTelemetryMeters` emits RED, worker, rate-limit degradation (`platform.rate_limit.degraded.total`), outbound HTTP, messaging outbox lag (`platform.messaging.outbox.lag`), replication lag (`platform_messaging_replication_lag_ms`), and DLQ depth (`wolverine_dead_letters`, `platform_messaging_dlq_messages`).
- **Outbound export mode (`Observability:Metrics:ExportMode`)**: `Otlp` (default, configured with `OtlpEndpoint`) or `None` (used in `Sample.WriteHost`/`Sample.ReadHost` offline defaults and automated tests).
- **Default**: **zero** public `/metrics` GET route exposed.
- **Opt-In Private-VPC `/metrics`**: Setting `Observability:Metrics:ExposeInternalScrapeEndpoint = true` requires at least one of `InternalScrapePort` or `ScrapeAuthorizationPolicy` (fails `.ValidateOnStart()` if both are blank) and enforces `.RequireHost($"*:{port}")` and/or `.RequireAuthorization(policy)` when calling `app.MapPlatformMetricsEndpoint(...)`.
