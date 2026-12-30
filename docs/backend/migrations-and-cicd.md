# Migrations & CI/CD

> **Status**: Active · **Owner**: Platform / Architecture · **Last updated**: 2026-12-20 · **Related**: [Platform Index](/overview/architecture), `US-059-08`, `FR-059-15`, `FR-059-16`, `NFR-059-05`

## Separated DDL / DML Execution

- **One-Shot Migrator**: Run every service container with `["--migrate-only"]` (e.g. Cloud Run Job or Compose `migrator` init container) using `Database:MigrationConnectionString` (DDL-capable role).
- **Runtime DML-Only Role**: Application containers run under least-privilege `<service>_runtime` roles with `AutoCreate.None`; `KernelDatabasePrivilegeGuard` fails startup if excessive DDL privileges exist.
- **Single-Image Packaging**: `build/Dockerfile.service` builds all 5 services with non-root `appuser` (UID `10001`), forwarding CLI args (`--migrate-only`, `reconcile-streams`, `resync-catalog`) through `/app/entrypoint.sh`.

## CI/CD Workflows

- **PR CI (`.github/workflows/ci.yml`)**: Formatting, zero-CVE `NuGetAuditMode=all`, Release build, unit/integration tests + `>= 80%` `/Domain/` coverage gate, single non-matrix CodeQL + Trivy FS scan, parallel 5-service `container-image-scan`, parallel Compose migration/smoke/rollback rehearsal (`< 15m`), contract drift (`verify-drift.ps1`), and docs checks.
- **Cloud Run CD (`.github/workflows/cd-cloud-run.yml`)**: Federated OIDC (`id-token: write`), one-shot migration Job before digest-pinned rollout (`--no-cpu-throttling`, `min-instances >= 1` for background/consumer/WS hosts).
- **Private-VPC Compose CD (`.github/workflows/cd-vpc-compose.yml`)**: Digest-pinned rollout using `infrastructure/deploy/vpc-compose/docker-compose.prod.yml` and `scripts/ci/rehearse-compose-deploy.ps1`.
- **Rollback (`.github/workflows/cd-rollback.yml`)**: Immutable digest rollback targeting `<= 5m` RTO.
