# Secrets & Security

> **Status**: Active · **Owner**: Platform / Architecture · **Last updated**: 2026-12-20 · **Related**: [Platform Index](/overview/architecture), [Runbook: Secret Vault Refresh Degraded](/operations/secret-vault-refresh-degraded), `US-059-05`, `FR-059-07`, `FR-059-08`, `FR-059-09`

## Authentication & Authorization

- **Firebase JWT Bearer**: RS256 verification via shared `IFirebaseJwksProvider` / `FirebaseTokenValidator` with `30s` clock skew.
- **Fail-Closed Policies**: Bare `[Authorize]` is rejected at startup by `KernelEndpointPolicyValidator`; endpoints require named policies (`AuthenticatedUser`, `NonAnonymousUser`, `Administrator`) or explicit `Authorization:AnonymousAllowList`.
- **Dual-Token Anti-CSRF**: `PlatformAntiCsrfMiddleware` runs post-Step-9 / pre-Step-10 inside the Step-6 RFC 7807 boundary returning `403 CSRF_VALIDATION_FAILED`. Evaluates `AntiCsrfOptions.AuthenticationCookieNames` so Bearer-only API requests carrying benign cookies bypass safely alongside HMAC-verified webhooks and `410 Gone` `[RetiredComplianceStub]` routes.
- **Test Isolation**: `TestAuthenticationHandler` (`AddKernelTestAuthentication`) throws outside `Testing` / `IntegrationTest` and validates explicit `KernelTestAuthMarker` opt-in.

## OWASP Guards & Rate Limiting

- **Headers & CORS**: `SecurityHeadersMiddleware`, `KernelCorsOptionsValidator` (blocks empty/`*` origins outside Dev/Test).
- **SSRF Egress Guard**: `OutboundEgressValidator` blocks private/link-local/metadata CIDRs and supports deterministic DNS injection for tests.
- **Fail-Safe Distributed Rate Limiting**: `FailSafeDistributedRateLimiterStore` uses Redis in multi-replica deployments, failing over to local per-replica buckets during Redis outages while logging `Warning` and incrementing `platform.rate_limit.degraded.total`.

## Secret Hydration (`env://` & `secret://`)

- Plaintext secret literals in JSON configuration files are blocked outside Dev/Test (`KernelSecretFileSourceGuard`).
- Synchronous `env://` resolution runs during config build; asynchronous `secret://` resolution hydrates from `DucDang.Platform.Secrets.Gcp` or `DucDang.Platform.Secrets.Aws` via `CloudSecretCache`.
- `SecretRefreshBackgroundService` refreshes cached secrets every `5m`, retaining last-known-good (LKG) values across transient vault outages (see [runbook](/operations/secret-vault-refresh-degraded)).
