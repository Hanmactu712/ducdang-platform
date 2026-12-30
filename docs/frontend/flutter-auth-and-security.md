# Core Flutter Authentication, 2FA & Client Security

> **Status**: Active · **Owner**: Platform / Security · **Last updated**: 2026-12-27 · **Related**: Constitution v10.0.0, [ADR-061-01](/architecture/adrs/ADR-061-01-core-flutter-platform), Contract: Auth & Security

## Authentication & 2FA/MFA (`ducdang_platform/auth.dart`)

- **Providers**: Email/password, Google, Facebook, built-in `AppleAuthProvider` (no redundant Apple package), and optional anonymous guest sessions with linking.
- **Token lifecycle**: `TokenRefreshCoordinator` enforces proactive pre-expiry refresh (default `5m` buffer) and single-flight deduplication (at most 1 fetcher call per expiry window). On consumer Web (`Persistence.LOCAL`), external sign-out or token revocation cancels timers, invalidates in-flight fetches, wipes vaults, and emits session teardown across tabs.
- **Web persistence**: Consumer Web uses Firebase Auth `Persistence.LOCAL`; high-security admin Web uses strictly `Persistence.NONE` + `InMemorySecureStorageVault`.
- **2FA/MFA defaults**: TOTP authenticator app enabled by default; SMS OTP disabled by default (`enableSmsFactor = false`) to preserve strict no-CDN CSP. Opt-in SMS hosts supply `webRecaptchaVerifierBuilder`.
- **Mandatory enforcement note**: Client `AuthGuardEvaluator` cannot stop direct API bypass—`mandatory` 2FA (`ADMIN_MFA_POLICY=mandatory`) **requires** backend JWT second-factor claim verification (`Constitution VI.10`).

## Client Security (`ducdang_platform/core.dart` & `ducdang_platform/security.dart`)

- **Forbidden secret keys**: `EnvironmentConfig.validate` rejects `_SECRET$`, `^SECRET_`, `PRIVATE_KEY`, `API_SECRET`, `SIGNING_KEY`, `CLIENT_SECRET`, `SERVICE_ROLE_KEY`, and `WEBHOOK_SECRET` (case-insensitive).
- **Vault key migration**: `VaultKeyMigrationHelper` migrates `v{N}:<namespace>:<key>` entries and atomically wipes only the owning namespace on logout.
- **Inactivity lock**: `InactivityLockGate` supports mobile biometric/PIN resume locking, configurable `WebInactivityPolicy` (`passThrough` default for `admin_app`; opt-in `idleForceRelogin`), and `isBypassActive` so public `/legal/*` routes remain accessible.
- **Screen protection**: `ScreenProtectionConfig` defaults to `platform.security/screen_protection` & `platform.security/screen_capture` with graceful `MissingPluginException` no-op fallback. `admin_app` passes `com.platform.admin/*` to preserve existing native handlers and release verification checks.
- **URL & input safety**: `SecureUrlHelper` blocks `javascript:`/`data:` and cleartext HTTP in release; `PlatformInputValidators` validates email, Vietnamese hotline, `MST` (`^\d{10}(-\d{3})?$`), and 6-digit TOTP codes.
