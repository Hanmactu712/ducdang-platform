# Changelog

All notable changes to `DucDang.Platform` are documented in this file.

The format follows [Keep a Changelog](https://keepachangelog.com/en/1.1.0/), and this project adheres to [Semantic Versioning](https://semver.org/spec/v2.0.0.html).

## [Unreleased]

## [1.0.0] - 2027-01-01

- Initial public release of unified single-assembly `DucDang.Platform` (`net10.0`) consolidating 12 modular opt-in platform capabilities (`Primitives`, `Hosting`, `Read.GraphQL`, `Messaging`, `Messaging.Aws`, `Messaging.Gcp`, `Secrets.Aws`, `Secrets.Gcp`, `Storage.S3`, `Storage.Firebase`, `Payments`, `Accounting.Vietnam`).
- Thin-host ASP.NET Core pipeline with FastEndpoints, OpenAPI, JWT auth, RBAC, rate limiting, RFC 7807 errors, EF Core migration runner and privilege guard, redacted Serilog, and OTLP-first OpenTelemetry with opt-in `ConfigureMetrics` hook and delegate-injected `MapPlatformMetricsEndpoint`.
- Broker-agnostic Wolverine messaging with durable outbox/inbox, RabbitMQ adapter (`RabbitMqTransportOptions` with `AutoPreDeclareTopology` and `ScopedUsernamePrefixes`), and optional AWS SNS/SQS and GCP Pub/Sub adapters.
- Multi-cloud secrets (AWS/GCP), storage (S3/Firebase), payment gateway contracts with mobile IAP verification, and Vietnamese e-invoicing adapters (VNPT, MISA, Viettel).
- Verified with unit tests, `Testcontainers` PostgreSQL/RabbitMQ/Wolverine integration tests, namespace-level `NetArchTest` isolation rules, and consumer smoke test.

## [0.0.0-dev] - 2026-12-30

- Bootstrapped unified single-assembly `DucDang.Platform` (`net9.0`) consolidating 12 modular opt-in platform capabilities.
- Removed pre-release Prometheus exporter dependency in favor of stable OTLP metrics plus opt-in `ConfigureMetrics` hook and delegate-injected `MapPlatformMetricsEndpoint`.
- Added explicit `RabbitMqTransportOptions` (`AutoPreDeclareTopology` / `ScopedUsernamePrefixes`) and local-only optional `appsettings.Base.json` configuration lookup.
- Added `Testcontainers` PostgreSQL/RabbitMQ/Wolverine integration tests and namespace-level `NetArchTest` isolation rules.
