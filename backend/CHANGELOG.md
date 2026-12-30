# Changelog

All notable changes to `DucDang.Platform` are documented in this file.

The format follows [Keep a Changelog](https://keepachangelog.com/en/1.1.0/), and this project adheres to [Semantic Versioning](https://semver.org/spec/v2.0.0.html).

## [Unreleased]

- Ready for initial `1.0.0` public release PR.

## [0.0.0-dev] - 2026-12-30

- Bootstrapped unified single-assembly `DucDang.Platform` (`net9.0`) consolidating 12 modular opt-in platform capabilities.
- Removed pre-release Prometheus exporter dependency in favor of stable OTLP metrics plus opt-in `ConfigureMetrics` hook and delegate-injected `MapPlatformMetricsEndpoint`.
- Added explicit `RabbitMqTransportOptions` (`AutoPreDeclareTopology` / `ScopedUsernamePrefixes`) and local-only optional `appsettings.Base.json` configuration lookup.
- Added `Testcontainers` PostgreSQL/RabbitMQ/Wolverine integration tests and namespace-level `NetArchTest` isolation rules.
