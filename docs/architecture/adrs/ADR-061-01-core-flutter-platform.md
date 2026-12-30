# ADR-061-01: Core Multi-Platform Flutter Platform (`apps/platform/*`)

> **Status**: Accepted · **Owner**: Platform / Frontend · **Last updated**: 2026-12-27 · **Related**: Constitution v10.0.0, Spec 061, ADR-043-01, [ADR-059-01](ADR-059-01-core-backend-platform.md)

## Context

Previously, reusable Flutter infrastructure, design tokens, authentication, notifications, and client security lived inside DucDang Platform-named packages under `apps/packages/app_*`. Building new multi-platform Flutter apps without pulling DucDang Platform branding, business logic, or unused native plugins required copy-pasting or tight coupling. Meanwhile, backend services already moved to decoupled opt-in packages under `shared/platform/*` (`ADR-059-01`).

## Decision

1. **8-Package Acyclic DAG under `apps/platform/*`**: Mirror `shared/platform/*` with application-agnostic, opt-in Flutter packages containing zero `Platform*` identifiers and zero `package:app_*` imports:
   - `ducdang_platform/core.dart` (zero `platform_*` deps)
   - `ducdang_platform/observability_firebase.dart` → `ducdang_platform/core.dart`
   - `ducdang_platform/design_system.dart` → `ducdang_platform/core.dart`
   - `ducdang_platform/security.dart` → `ducdang_platform/core.dart`, `ducdang_platform/design_system.dart`
   - `ducdang_platform/auth.dart` → `ducdang_platform/core.dart`, `ducdang_platform/design_system.dart`
   - `ducdang_platform/compliance_vn.dart` → `ducdang_platform/core.dart`, `ducdang_platform/design_system.dart`
   - `ducdang_platform/notifications.dart` → `ducdang_platform/core.dart`, `ducdang_platform/design_system.dart` (zero `graphql_flutter` dependency)
   - `ducdang_platform/payments.dart` → `ducdang_platform/core.dart`, `ducdang_platform/design_system.dart`, `ducdang_platform/compliance_vn.dart`
2. **Barrel-Only Public API & Layered Structure**: Every package uses `apps/analysis_options.yaml` (`public_member_api_docs: true`, strict casts/inference/raw-types). Cross-package imports of `lib/src/**` are forbidden. Feature/capability packages enforce `lib/src/{domain,data,presentation}/` purity.
3. **Zero-Churn Thin Wrappers in `apps/packages/*`**: Refactor `app_shared`, `app_identity`, `app_wallet_affiliate`, and `app_notifications` into thin DucDang Platform wrappers over `apps/platform/*`. Retain backward-compatible `Platform*` typedefs, forwarding wrappers, fonts (`BeVietnamPro`, `JetBrainsMono`, `Roboto`), and all 5 barrels in `app_shared` so `app_agent_workspaces` and `app_admin` incur zero breaking call-site churn.
4. **Strictly Frontend-Only Scope**: Feature `061` makes zero edits to `services/` or `shared/contracts/`. Existing DucDang Platform numeric JSON fiat fields are parsed strictly at the `app_wallet_affiliate` DTO boundary into exact integer `Money`. Mobile `platform_app` retains `COMPANION_SYNC_ONLY` (`BR-043-01`); admin Web retains `Persistence.NONE` and `com.platform.admin/*` native channels.
5. **3-State MoIT Compliance & Split Pricing Authority**: Introduce `MoitComplianceMode` (`notRequired`, `pendingReview`, `approved`) with a self-hosted badge (`img-src 'self'`) and 7 publicly accessible disclosure routes. Web checkout uses backend-authoritative `Money` quotes; Mobile IAP UI uses StoreKit/Google Play localized pricing while backend receipt verification remains authoritative for entitlements.
6. **Separate `ADR-059-01` Lifecycle**: Generic B2B invoice capture lives inside core `ducdang_platform/payments.dart` checkout and `samples/flutter_platform_sample/` only. DucDang Platform-specific B2B VAT/e-invoice UI (`ADR-059-01`) remains deferred to its follow-up PR before `2027-03-20`.
7. **Standalone Sandboxed Reference Sample**: Deliver `samples/flutter_platform_sample/` (mirroring `samples/Sample.*` per `Constitution B9`) referencing only `apps/platform/*` with 100% self-contained sandbox adapters by default and optional live Firebase mode.

## Alternatives Considered

- **Single monolithic `platform_flutter` package**: Rejected — forces minimal apps to carry Crashlytics, IAP, payment, and compliance dependencies/assets.
- **Immediate monorepo-wide rename of `Platform*` call sites**: Rejected — expands blast radius across `app_agent_workspaces` and `app_admin` with zero functional benefit.
- **External pub.dev / private registry publishing**: Rejected — in-repo path packages allow atomic cross-package refactors and single-PR CI validation.
- **Hotlinking the MoIT badge or embedding payment iframes**: Rejected — violates strict `img-src 'self'` CSP and increases clickjacking/phishing risk.

## Consequences

- New multi-platform Flutter apps can opt into only the capabilities they need and rebrand via `BrandThemeConfig` without forking core code.
- `scripts/perf/verify-flutter-structure.ps1`, `scripts/perf/verify-flutter-coverage.ps1`, `scripts/build/build-flutter-release.ps1`, `scripts/build/verify-release-artifacts.ps1`, and `.github/workflows/ci.yml` enforce isolation, DAG acyclicity, coverage, secret scanning, and tri-platform builds.
- Mandatory 2FA enforcement in production still requires backend JWT second-factor claim verification alongside client `AuthGuardEvaluator` (`Constitution VI.10`).
