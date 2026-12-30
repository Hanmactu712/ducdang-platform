# Core Flutter Platform Architecture

> **Status**: Active · **Owner**: Platform / Frontend · **Last updated**: 2026-12-27 · **Related**: Constitution v10.0.0, [ADR-061-01](/architecture/adrs/ADR-061-01-core-flutter-platform), Spec 061

The reusable Flutter core platform mirrors backend `shared/platform/*` with 8 decoupled, opt-in packages under `apps/platform/*`. Core packages contain zero `Platform*` identifiers and zero `package:app_*` imports.

## Package Dependency DAG

```mermaid
flowchart TD
    Core["ducdang_platform/core.dart"]
    Crash["ducdang_platform/observability_firebase.dart"]
    DS["ducdang_platform/design_system.dart"]
    Sec["ducdang_platform/security.dart"]
    Auth["ducdang_platform/auth.dart"]
    Moit["ducdang_platform/compliance_vn.dart"]
    Notif["ducdang_platform/notifications.dart"]
    Pay["ducdang_platform/payments.dart"]

    Crash --> Core
    DS --> Core
    Sec --> Core
    Sec --> DS
    Auth --> Core
    Auth --> DS
    Moit --> Core
    Moit --> DS
    Notif --> Core
    Notif --> DS
    Pay --> Core
    Pay --> DS
    Pay --> Moit
```

## Key Architectural Rules

- **Barrel-only public API**: Cross-package imports of `lib/src/**` are forbidden and enforced by `scripts/perf/verify-flutter-structure.ps1`.
- **Layer purity**: Capability packages (`ducdang_platform/auth.dart`, `ducdang_platform/compliance_vn.dart`, `ducdang_platform/payments.dart`, `ducdang_platform/notifications.dart`, `ducdang_platform/security.dart`) enforce `lib/src/{domain,data,presentation}/` purity.
- **White-label customization**: Host apps inject `BrandThemeConfig` into `ThemeFactory` (`ThemeCubit` + `LocaleCubit` for `en`/`vi`) without forking core code.
- **Thin DucDang Platform wrapper compatibility**: `app_shared` preserves backward-compatible `Platform*` typedefs, fonts (`BeVietnamPro`, `JetBrainsMono`, `Roboto`), and all 5 barrels so `app_agent_workspaces` and `app_admin` incur zero breaking call-site churn.
- **Standalone reference sample**: `samples/flutter_platform_sample/` boots 100% self-contained in sandbox mode referencing only `apps/platform/*`.
