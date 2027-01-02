# Flutter Startup Performance & CI Gates

> **Status**: Reference (Legacy Monorepo Baseline) · **Owner**: Platform Engineering · **Last updated**: 2027-01-01 · **Related**: `specs/056-flutter-apps-perf-hardening/spec.md`, `US-056-01`, `FR-056-01`..`FR-056-08`, `NFR-056-01`..`NFR-056-03`, `SC-056-01`, `SC-056-09`

This runbook documents the non-blocking cold-start architecture, fail-closed cached-session verification, deferred Web chunk loading, and automated Playwright / mobile startup gates for `platform_app` and `admin_app`.

> [!NOTE]
> This runbook documents the startup architecture and Playwright/mobile gates from the original consuming monorepo (`apps/platform_app`, `apps/admin_app`, `scripts/perf/*`). In this standalone `ducdang-platform` repository, the reusable primitives (`DeferredRouteGate`, `StartupClockBridge`, `StartupInteractiveMarker`, `StartupPerformanceTracker`, `ConnectivityRestoredMonitor`) ship under `frontend/ducdang_platform/lib/src/core/`, and CI runs `flutter analyze --fatal-infos`, `flutter test --coverage`, `scripts/check-frontend-coverage.mjs` (`>= 80%`), `scripts/check-isolation.mjs`, and `scripts/smoke-test-frontend.mjs`. See [Core Architecture](/frontend/flutter-core-architecture).

## Startup & Fail-Closed Session Architecture

```mermaid
flowchart TD
    A["Process / Browser Launch"] --> B["Sync Storage Read (SharedPreferences)"]
    B --> C["Non-blocking Firebase Init (<=200ms frame cap)"]
    B --> D{"Cached User Present?"}
    D -- "No" --> E["Interactive Login (/login) <= 3.0s p90"]
    D -- "Yes" --> F["Enter Shell in verifyingSession + Skeleton"]
    F --> G["Background Verify GET /users/me"]
    G -- "200 OK" --> H["Authenticated + Load Deferred Modules"]
    G -- "401/403" --> I["Fail-Closed Sign Out -> /login"]
    G -- "Transient Error" --> J["Retry Backoff 2s..60s + Connectivity Stream"]
```

### Core Guarantees

- **Zero third-party Web CDNs (`FR-056-01`)**: Both `apps/platform_app` and `apps/admin_app` build with `--no-web-resources-cdn`, self-host CanvasKit (`/canvaskit/`), vendored `firebase@13.1.0` ESM/compat bundles (`/vendor/firebase/13.1.0/`), and local BeVietnamPro, JetBrainsMono, and Roboto font assets (`google_fonts` removed).
- **Non-blocking DI & Root Providers (`FR-056-02`, `FR-056-03`)**: `setupServiceLocator` registers `ApiClient`, `AppGraphQLClient`, repositories, and push services as lazy singletons; `platform_app` restricts the root `MultiBlocProvider` to 4 boot-critical cubits (`ThemeCubit`, `LocaleCubit`, `AuthCubit`, `UnreadCountCubit`), mounting shell cubits inside `_ConsumerShellBlocScope` and deferring push/alerts listeners until `AuthStatus.authenticated`.
- **Fail-closed Session Verification (`FR-056-04`)**: Cached sessions transition into `AuthStatus.verifyingSession`, blocking workspace/wallet network mutations until `/api/v1/users/me` succeeds and retrying transient failures on a `2s..60s` exponential backoff wired to `ConnectivityRestoredMonitor`.
- **Deferred Route Splitting (`FR-056-05`, `FR-056-06`)**: Heavy UI feature modules load lazily behind `DeferredRouteGate` (consumer shell routes + all 10 admin modules).
- **Instant Web Boot Loader (`FR-056-06`)**: `#platform-boot-loader` paints before `main.dart.js`, respects `prefers-reduced-motion: reduce`, and is removed on `flutter-first-frame`.

## Verification Gates & CI Scripts

| Target | Script / Workflow | Thresholds |
| --- | --- | --- |
| Web (`platform_app`, `admin_app`) | `node scripts/perf/verify-web-startup.mjs` (CI `flutter-verify`) | Loader `<= 1000 ms`, interactive p90 `<= 3000 ms` @ 50 Mbps, warm `<` cold transfer, `<= 16.67 ms` rAF p95, `0` Long Tasks `> 50 ms`, `0` CDN requests, gzip `main.dart.js` `<= 1.5 MB` (`1.2 MB` admin) |
| Coverage & Format | `scripts/perf/verify-flutter-coverage.ps1` | `>= 80%` line coverage per package, `100%` line coverage on `*_cubit.dart` and `*_bloc.dart` |
| Structure Governance | `scripts/perf/verify-flutter-structure.ps1` | `0` multi-public-widget files, `0` out-of-boundary `sl`/`adminSl`/`GetIt`, `0` empty catches, routers `<= 300` lines, clean DAG |
| Mobile (`android`, `ios`) | `scripts/perf/measure-mobile-startup.ps1` (`.github/workflows/flutter-mobile-perf.yml`) | `[platform.startup]` p90 `<= 3000 ms`, warm resume `<=` cold, `0` premature API calls |

### Running Locally

```powershell
# 1. Build self-hosted Web release bundles
Push-Location apps/platform_app; flutter build web --release --no-web-resources-cdn; Pop-Location
Push-Location apps/admin_app; flutter build web --release --no-web-resources-cdn; Pop-Location

# 2. Run Playwright startup, smoothness, CDN, CSP & bundle size gate
node scripts/perf/verify-web-startup.mjs --app all --runs 5
```
