# Flutter Security & Release Hardening

> **Status**: Reference (Legacy Monorepo Baseline) · **Owner**: Platform Engineering · **Last updated**: 2027-01-01 · **Related**: `US-056-03`, `FR-056-17`, `FR-056-24`..`FR-056-35`, `SEC-056-01`..`SEC-056-13`

This operational guide documents the client-side defense-in-depth controls, build-time secret injection, Web Content Security Policy (CSP), clipboard screening, and mobile anti-capture/R8 hardening applied across `platform_app`, `admin_app`, and all six shared Dart packages.

> [!NOTE]
> The table and commands below reflect the original monorepo verification suite (`apps/platform_app`, `apps/admin_app`, `scripts/perf/*`, `scripts/build/*`). In this standalone `ducdang-platform` repository, the consolidated package lives at `frontend/ducdang_platform/` and is verified via `test/architecture/layer_boundary_test.dart`, `scripts/check-isolation.mjs`, `scripts/check-frontend-coverage.mjs`, `scripts/smoke-test-frontend.mjs`, and `.github/workflows/ci.yml`. See [Core Architecture](/frontend/flutter-core-architecture) and [Auth & Security](/frontend/flutter-auth-and-security) for the current APIs (`RedirectSafetyPolicy`, `SecureTransportPolicy`, `RouteParamValidator`, `PlatformClipboardService`, `DefaultMediaExportService`, `PiiSanitizer`, and `ScreenProtectionGate`).

## Defense-in-Depth Control Architecture

```mermaid
flowchart LR
    U["User / Deep Link / API"] --> R["RedirectSafetyPolicy & RouteParamValidator"]
    R --> G["Router Guard & Fallback 404"]
    U --> N["SecureTransportPolicy & AuthInterceptor"]
    N --> T["TLS / WSS & Single-Shot 401 Retry"]
    U --> C["AppClipboardService"]
    C --> P["Token, Secret & PII Screening"]
    U --> M["Mobile Admin Privacy Shield"]
    M --> A["Android FLAG_SECURE / R8 + iOS UIScreen Blur"]
    W["Firebase Hosting + index.html"] --> H["Strict CSP, XFO DENY, nosniff, Zero Source Maps"]
```

## Implemented Security Controls (`SEC-056-01`..`SEC-056-13`)

| Finding | Control & Canonical Location | Verification Gate |
| ------- | ---------------------------- | ----------------- |
| `SEC-056-01` | Required `retryClient` + `AppLogger` in `auth_interceptor.dart`; 1-shot 401/`UNAUTHENTICATED` refresh retry in `app_graphql_client.dart` | `apps/packages/app_shared/test/security/auth_interceptor_retry_test.dart` |
| `SEC-056-02` | Centralized `RedirectSafetyPolicy` (bounded 3-pass decode, zero traversal/scheme/backslash/CRLF) in `redirect_safety_policy.dart` | `apps/packages/app_shared/test/security/redirect_param_transport_auth_config_test.dart` |
| `SEC-056-03` | `SecureTransportPolicy` enforcing `https://`/`wss://` outside loopback debug in `secure_transport_policy.dart` | `apps/packages/app_shared/test/security/redirect_param_transport_auth_config_test.dart` |
| `SEC-056-04`, `SEC-056-07` | Zero hardcoded Google OAuth client IDs or production URL fallbacks via `auth_build_config.dart` & `service_endpoints_config.dart` | `apps/packages/app_shared/test/security/redirect_param_transport_auth_config_test.dart` |
| `SEC-056-05`, `SEC-056-06` | Structured `AppLogger` error reporting & Crashlytics fatal capture without `developer.log` across auth, push, and wallet paths | `apps/platform_app/test/app/zone_logging_crashlytics_test.dart` |
| `SEC-056-08` | `AdminScreenProtectionGate` + `FLAG_SECURE`, `allowBackup=false`, `usesCleartextTraffic=false`, iOS `capturedDidChangeNotification` blur + `NSFaceIDUsageDescription` | `apps/admin_app/test/security/admin_screen_protection_gate_test.dart` |
| `SEC-056-09` | Strict Web CSP & security headers (`X-Frame-Options: DENY`, `nosniff`, HSTS, no `unsafe-eval`) in `firebase.json` & `<meta>` CSP | `node scripts/perf/verify-web-startup.mjs --app all --runs 5 --enforced-csp` |
| `SEC-056-10` | `PiiSanitizer` redaction in `firebase_crashlytics_service.dart` | `apps/platform_app/test/app/zone_logging_crashlytics_test.dart` |
| `SEC-056-11` | `RouteParamValidator` eliminating unsafe route parameter `!` unwraps | `apps/platform_app/test/app/router_security_regression_test.dart` |
| `SEC-056-12` | Centralized `AppClipboardService` screening secrets/JWT/PII; `SharePlus` & `Clipboard` isolated out of `ReferralCubit` | `apps/packages/app_shared/test/platform/app_clipboard_service_test.dart` |
| `SEC-056-13` | Android R8/ProGuard (`isMinifyEnabled = true`, `isShrinkResources = true`), `--obfuscate --split-debug-info`, and `--no-source-maps` Web builds | `./scripts/build/verify-release-artifacts.ps1` |

## Release Build & Artifact Verification Commands

All production builds must inject required runtime configuration via `--dart-define` or environment variables (`OAUTH_SERVER_CLIENT_ID`, `API_BASE_URL`, and optional per-service `https://`/`wss://` overrides). Hardcoded client IDs are rejected in non-debug builds.

```powershell
# 1. Validate release configuration, CSP headers, and native mobile hardening
pwsh -NoProfile -File scripts/build/verify-release-artifacts.ps1 -RequireBuiltWebArtifacts

# 2. Build hardened Web / Android / iOS artifacts with required defines
pwsh -NoProfile -File scripts/build/build-flutter-release.ps1 -Target web -App all

# 3. Verify enforced Chromium CSP & Web startup SLAs
node scripts/perf/verify-web-startup.mjs --app all --runs 5 --enforced-csp
```
