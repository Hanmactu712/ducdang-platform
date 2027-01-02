# Migrating From Legacy Multi-Package Platform

This guide helps downstream applications upgrade from the legacy multi-package layout (`Platform.*` / `platform_*`) to unified `DucDang.Platform` and `ducdang_platform`.

## Backend Mapping (`DucDang.Platform`)

| Legacy Package | Unified Namespace |
| --- | --- |
| `Platform.Primitives` | `DucDang.Platform.Primitives.*` |
| `Platform.Hosting` | `DucDang.Platform.Hosting.*` |
| `Platform.Read.GraphQL` | `DucDang.Platform.Read.GraphQL.*` |
| `Platform.Messaging` / `.Aws` / `.Gcp` | `DucDang.Platform.Messaging.*` |
| `Platform.Secrets.Aws` / `.Gcp` | `DucDang.Platform.Secrets.*` |
| `Platform.Storage.S3` / `.Firebase` | `DucDang.Platform.Storage.*` |
| `Platform.Payments` | `DucDang.Platform.Payments.*` |
| `Platform.Accounting.Vietnam` | `DucDang.Platform.Accounting.Vietnam.*` |

### Key API Updates

- Replace legacy branded messaging helpers (`Add...KernelMessaging` / `Configure...`) with `AddPlatformMessaging` / `ConfigurePlatform` and neutral `Platform*` policy/header names.
- If your runtime RabbitMQ user relies on pre-provisioned topology definitions, configure `Messaging:Transport:RabbitMq:ScopedUsernamePrefixes` (or `AutoPreDeclareTopology: false`).
- If you expose Prometheus `/metrics`, install `OpenTelemetry.Exporter.Prometheus.AspNetCore` in your host app, register it via `profile.ConfigureMetrics`, and pass the mapping delegate to `app.MapPlatformMetricsEndpoint((e, p) => e.MapPrometheusScrapingEndpoint(p))`.
- **Single-Assembly Domain Isolation**: Because `DucDang.Platform.Primitives` ships inside the single `DucDang.Platform` assembly, enforce Domain-layer purity in consuming monorepos with namespace-level `NetArchTest` rules forbidding references to hosting, messaging, GraphQL, or cloud SDK namespaces.

## Frontend Mapping (`ducdang_platform`)

- Replace all `platform_*` dependencies with a single `ducdang_platform` dependency (`pub.dev` or `frontend-vX.Y.Z` Git tag with `path: frontend/ducdang_platform`).
- Upgrade SDK floor to Dart `>=3.13.0 <4.0.0` and Flutter `>=3.47.0`, importing `package:material_ui/material_ui.dart` and `package:cupertino_ui/cupertino_ui.dart` in place of legacy SDK `flutter/material.dart` / `flutter/cupertino.dart` barrels.
- Replace per-package localization delegates with the single `DucDangPlatformLocalizations.delegate` (plus `GlobalMaterialLocalizations.delegate` from `material_ui`, `GlobalWidgetsLocalizations.delegate` from `flutter_localizations`, and `GlobalCupertinoLocalizations.delegate` from `cupertino_ui`).
- Replace `package:platform_<cap>/...` imports with `package:ducdang_platform/<cap>.dart` (or `package:ducdang_platform/ducdang_platform.dart`).
- Remove any unused transitive platform packages (such as `graphql_flutter` or `flutter_form_builder`) if your app does not import them directly.
