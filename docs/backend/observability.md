# Observability (Logs, Tracing & Metrics)

> **Status**: Active · **Owner**: Platform / Architecture · **Last updated**: 2026-12-20 · **Related**: [Platform Index](/overview/architecture), `US-059-04`, `FR-059-10`, `NFR-059-03`

## Structured Logging (`PlatformLoggingOptions`)

- **`ReadableConsole`**: Human-readable local developer output.
- **`CompactJson`**: Cloud-native CLEF JSON output via `Serilog.Formatting.Compact` (default for Staging/Production).
- **`RollingFile`**: Local/on-prem bounded rolling file sink via `Serilog.Sinks.File`.
- **100% Redaction**: `RedactingSerilogEnricherAndPolicy` masks tokens, cookies, API keys, passwords, connection strings, and raw personal identifiers across **every** sink mode.

## Distributed Tracing

- W3C `traceparent` propagation through `CorrelationIdMiddleware` (HTTP + messaging).
- `RedactingActivityProcessor` sanitizes outbound span attributes before export.

## OTLP-First Metrics (`PlatformMetricsOptions`)

- `PlatformTelemetryMeters` emits RED, worker, rate-limit degradation (`platform.rate_limit.degraded.total`), outbound HTTP, messaging outbox lag (`platform.messaging.outbox.lag`), replication lag (`platform_messaging_replication_lag_ms`), and DLQ depth (`wolverine_dead_letters`, `platform_messaging_dlq_messages`).
- **Default**: OTLP push exporter enabled; **zero** public `/metrics` GET route exposed.
- **Opt-In Private-VPC `/metrics`**: Setting `Observability:Metrics:ExposeInternalScrapeEndpoint = true` requires at least one of `InternalScrapePort` or `ScrapeAuthorizationPolicy` (fails `.ValidateOnStart()` if both are blank) and enforces `.RequireHost($"*:{port}")` and/or `.RequireAuthorization(policy)`.
