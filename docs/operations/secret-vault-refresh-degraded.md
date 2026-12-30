# Runbook: Secret Vault Refresh Degraded

> **Status**: Active · **Owner**: Platform / SRE · **Last updated**: 2026-12-20 · **Related**: [Secrets & Security](/backend/secrets-and-security), Alert Rules, `FR-059-07`

## Symptoms

- Alert `SecretVaultRefreshDegraded` firing (`>= 3` consecutive `5m` refresh failures in `SecretRefreshBackgroundService`).
- Warning logs indicating `CloudSecretCache` is serving last-known-good (LKG) values.

## Impact

- Live traffic continues unaffected using in-memory LKG secret values.
- **Risk**: Secret rotations will not take effect and newly restarted replicas may fail fast on startup if vault access remains down.

## Triage & Remediation

1. Inspect structured logs for the failing `ISecretSource` (`DucDang.Platform.Secrets.Gcp` or `DucDang.Platform.Secrets.Aws`) — never print secret values.
2. Verify workload identity / IAM role permissions (`roles/secretmanager.secretAccessor` or `secretsmanager:GetSecretValue`) and VPC egress to the vault endpoint.
3. Confirm secret URI names match deployed vault versions and are not disabled/destroyed.
4. After restoring access, verify the next `5m` refresh tick succeeds cleanly (zero new `platform_secret_refresh_failures_total` increments) before rotating credentials or scaling new replicas.
