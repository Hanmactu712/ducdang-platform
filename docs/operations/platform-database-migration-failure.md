# Runbook: Platform Database Startup Migration Failure or Advisory Lock Timeout

> **Status**: Active · **Owner**: Platform / SRE · **Last updated**: 2026-11-21 · **Related**: `docs/adr/ADR-047-01-kernel-infrastructure-consolidation.md`, FR-047-41, NFR-047-04

## Alert / Symptom

A microservice pod fails readiness or crashes during startup (`RunPlatformKernelHostAsync` / `KernelDatabaseMigrationRunner.MigrateEfCoreWithAdvisoryLockAsync`) with:

- `pg_advisory_lock` timeout (`platform_migrate_<schema>`) across bounded retries.
- Schema migration SQL error or pending-model mismatch when `Database:EnableStartupMigrations` is enabled.

## Impact

- New replica revisions fail rolling updates while existing healthy pods continue serving traffic.
- In `Staging`/`Production`, automatic startup DDL is disabled by default (`FR-047-41`); migrations run as a dedicated pre-deploy job unless explicitly overridden.

## Dashboards & Queries

- Dashboard: `DucDang Platform / Platform Kernel — Host Lifecycle & PostgreSQL`
- Logs: `CorrelationId` empty at startup; filter `ServiceName = "<service>" AND SourceContext = "Platform.Kernel.Migrations"`
- DB Query: `SELECT locktype, objid, pid, granted FROM pg_locks WHERE locktype = 'advisory';`

## Diagnosis

1. Inspect pod logs for `Platform.Kernel.Migrations` retry attempts (`MigrationMaxRetries`) and exact PostgreSQL error code.
2. Query `pg_stat_activity` and `pg_locks` on the target PostgreSQL cluster to check whether an abandoned session or long-running DDL holds the schema advisory lock.
3. Verify `Database:EnableStartupMigrations` and `SKIP_STARTUP_MIGRATIONS` environment variables match the environment policy (`true` by default only in `Development`).

## Mitigation

1. For stuck advisory locks caused by a crashed job pod, terminate the orphaned PostgreSQL backend (`SELECT pg_terminate_backend(<pid>);`) after confirming no active migration job is running.
2. For broken forward migrations blocking urgent restarts, roll back the deployment revision and run the pre-deploy migration job in isolation before scaling replicas.

## Rollback

Revert the deployment tag to the previous immutable image and restore from WAL/PITR only if destructive DDL already committed (`docs/operations/backup-dr.md`).

## Escalation

Page Platform / DBA On-Call if PostgreSQL locks cannot be released within 10 minutes or schema drift prevents replica rollout.
