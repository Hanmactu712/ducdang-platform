# ADR-059-01: Industrial Event-Driven Core Backend Platform & Scoped `Constitution III` Deferral

> **Status**: Accepted · **Owner**: Platform / Architecture · **Last updated**: 2026-12-20 · **Related**: `US-059-01..09`, `BR-059-01..08`, `FR-059-01..18`, `ADR-058-01`, `ADR-043-01`

## Status

Accepted

## Context

Feature `059-core-backend-platform` evolves DucDang Platform's shared backend libraries (`shared/kernel/`, `shared/wolverine/`, `shared/contracts/`, `shared/llm/`) into 12 decoupled, application-agnostic, compiler-XML-documented `Platform.*` modules under `shared/platform/*` alongside 3 DucDang Platform-specific shared assemblies under `shared/platform/*`, cuts over all 5 microservices (`identity`, `inference-orchestrator`, `ledger`, `notification`, `platform-read`) directly with zero type-forwarding shims (`Constitution I`), adds additive corporate B2B tax and Vietnam Decree 123/2020 & 70/2025 e-invoice contracts on `ledger` and `platform-read`, ships opt-in `DucDang.Platform.Payments` mobile IAP capabilities (while keeping DucDang Platform's `ledger` configured to `COMPANION_SYNC_ONLY` per `BR-043-01`), and adds a standalone two-host CQRS reference sample under `samples/`.

While Feature `059` executes, the Flutter client monorepo (`apps/`) remains frozen until the follow-up client cutover PR tracked alongside `ADR-058-01`. `Constitution III` requires contract changes, catalog exports, and C#/Dart DTO updates to ship in the same PR.

## Decision

1. **Direct Modular Cutover (`FR-059-01`)**: Replace `shared/kernel/`, `shared/wolverine/`, and `shared/llm/` directly with `shared/platform/*` (12 capability-grouped `Platform.*` modules) and `shared/platform/*` (`App.Contracts`, pure zero-NuGet `App.Shared`, relocated `Platform.Llm`) with zero `TypeForwardedTo` shims, governed by `Constitution v9.0.0`.
2. **Scoped Transitional `Constitution III` Deviation (Dart Codegen Deferral)**:
   - **Rule ID**: `III` (Contract-First Catalog — same-PR Dart DTO regeneration).
   - **Justification**: Backend Feature `059` introduces strictly additive, backward-compatible contracts (optional B2B VAT fields on `POST /api/v1/billing/orders`, `/api/v1/billing/orders/{orderId}/e-invoice/replace`, `/api/v1/webhooks/einvoice/{provider}`, admin e-invoice retry/resolve-review endpoints, `myOrderEInvoice(orderId)`, `adminEInvoices`, `adminAccountingEntries`, and `GET /api/v1/admin/exports/accounting-einvoices`). All existing endpoints, fields, and wire headers (`X-Platform-*`, `x-platform-*`, `platform:ws:revoke`) remain 100% compatible with frozen `apps/`.
   - **Blast-Radius Scope**: Dart DTO/GraphQL regeneration in `apps/packages/{app_wallet_affiliate,app_admin}` only. All backend contracts in `shared/contracts/` (`openapi/`, `graphql/`, `matrices/`, `App.Contracts/IntegrationEvents/`) are authored and verified via `verify-drift.ps1` in this same feature PR.
   - **Mandatory Expiry / Review Date**: **`2027-03-20`**, or merge of the follow-up Flutter cutover PR, whichever occurs first.
3. **Coexistence of Opt-In IAP and `COMPANION_SYNC_ONLY`**: `DucDang.Platform.Payments` provides opt-in Apple App Store (Root CA X.509 JWS) and Google Play (OIDC + RTDN + Developer API) verification for consuming applications and `samples/`, while DucDang Platform's live `ledger` service retains `COMPANION_SYNC_ONLY` by default (`BR-043-01`).
4. **Zero-PII Vietnam e-Invoicing**: Corporate B2B VAT metadata (`MST` matching `^\d{10}(-\d{3})?$`, legal name, business address) is persisted; individual buyer fields (including 12-digit personal `CCCD`) are passed strictly ephemerally in-memory during synchronous replacement and never written to disk or echoed in HTTP responses (`Constitution VI.6`).

## Alternatives

| Option | Pros | Cons |
| --- | --- | --- |
| Keep `Platform.Kernel` with `TypeForwardedTo` shims | Incremental per-service PRs | Violates `Constitution I`; doubles public API surface and `CS1591` maintenance burden |
| Modify frozen `apps/` in Feature `059` | Immediate Dart parity | Expands blast radius into frozen client workstream and breaks isolation of backend platform refactor |
| Defer Dart codegen with expiring `ADR-059-01` (chosen) | Keeps `apps/` untouched and wire-compatible; ships complete backend contract catalog verified by `verify-drift.ps1` | Follow-up Flutter cutover PR must consume new e-invoice contracts before `2027-03-20` |

## Consequences

- **Positive**: Clean, dependency-isolated `Platform.*` modules usable standalone by new event-driven CQRS apps; zero regression for frozen `apps/`; strict Zero-PII Decree 123/2020 & 70/2025 compliance; explicit time-boxed deviation governance.
- **Negative / trade-offs**: `apps/` does not yet expose UI flows for B2B `MST` capture or post-settlement replacement e-invoices until the follow-up client PR lands.
- **Follow-ups**: Execute the Flutter client cutover PR (covering both `ADR-058-01` and `ADR-059-01`) before `2027-03-20`, and audit expiry at the next quarterly architecture review (`Constitution XI.6`).
