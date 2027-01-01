# Core Flutter Authentication, 2FA & Client Security

> **Status**: Active · **Owner**: Platform / Security · **Last updated**: 2027-01-01 · **Related**: [ADR-061-01](/architecture/adrs/ADR-061-01-core-flutter-platform), [Core Architecture](/frontend/flutter-core-architecture)

## Authentication & 2FA/MFA (`ducdang_platform/auth.dart`)

- **Providers (`AuthProviderType`)**: `emailPassword`, `google`, `facebook`, `apple` (via Firebase built-in `AppleAuthProvider`), and optional `anonymous` guest sessions with account linking. On Web, federated sign-in and linking use `signInWithPopup` / `linkWithPopup`; on IO platforms they use `signInWithProvider` / `linkWithProvider`.
- **Token lifecycle (`TokenRefreshCoordinator`)**: Enforces proactive pre-expiry refresh (default `preExpiryBuffer = 5 minutes`) and single-flight deduplication (at most one in-flight fetcher call). `handleExternalSignOutOrRevocation()` increments the session epoch to drop racing refreshes, cancels timers, wipes the attached `SecureStorageVault`, calls `SessionLifecycleNotifier.notifyTeardown('external_revocation')`, and invokes the external sign-out callback. Call `onAppResumed()` on foreground resume to reschedule or immediately trigger refresh.
- **Web persistence (`WebAuthPersistenceMode`)**: Consumer Web defaults to Firebase Auth `Persistence.LOCAL` (`local`); high-security admin Web configures `Persistence.NONE` (`none`) paired with `InMemorySecureStorageVault`.
- **2FA/MFA defaults (`MfaConfig`)**: TOTP authenticator app enabled by default (`enableTotpFactor = true`); SMS OTP disabled by default (`enableSmsFactor = false`) to preserve strict no-CDN CSP. Opt-in SMS hosts supply `webRecaptchaVerifierBuilder`.
- **Ordered route guard (`AuthGuardEvaluator`)**: Evaluates access in strict priority order and returns `null` when already at the target route (anti-loop guarantee):
  1. Public MoIT legal routes (`publicLegalPrefixes`, default `{'/legal'}`) → `AllowAccess`
  2. Pending MFA challenge → `RedirectToMfaChallenge`
  3. Unauthenticated (and not verifying session) → `RedirectToLogin(currentUri)`
  4. When `isVerifyingSession` or `account == null` → `AllowAccess`
  5. When `MfaPolicy.mandatory`: anonymous → `RedirectToPermanentAccountRequired`; unverified email without verified federated provider → `RedirectToEmailVerification`; zero enrolled factors → `RedirectToMfaEnrollment`
  6. When `enablePendingDeletionGuard` and `AccountDeletionStatus.pendingDeletion` → `RedirectToPendingDeletionGate`
  7. Otherwise → `AllowAccess`
- **Mandatory enforcement note**: Client `AuthGuardEvaluator` cannot prevent direct API bypass—`MfaPolicy.mandatory` **requires** backend JWT second-factor claim verification.

## Client Security (`ducdang_platform/core.dart` & `ducdang_platform/security.dart`)

- **Forbidden secret keys (`EnvironmentConfig.validate`)**: Rejects `publicFlags` keys matching any of 8 case-insensitive patterns: `_SECRET$`, `^SECRET_`, `PRIVATE_KEY`, `API_SECRET`, `SIGNING_KEY`, `CLIENT_SECRET`, `SERVICE_ROLE_KEY`, and `WEBHOOK_SECRET`. In non-debug builds, every service endpoint must use `https://` or `wss://`.
- **Vault key migration**: `VaultKeyMigrationHelper` migrates `v{N}:<namespace>:<key>` entries and atomically wipes only the owning namespace on logout.
- **Redirect & route parameter safety**:
  - `RedirectSafetyPolicy` enforces relative `/` paths (no `//`, backslashes, or control characters), performs bounded 3-pass `Uri.decodeComponent` decoding (rejecting nested encoding), blocks schemes/authority/userinfo and `.`/`..` traversal segments, matches `allowedExactPaths` or `allowedPrefixes` (validating trailing segments via `RouteParamValidator.validateSafeId`), rejects `disallowedPaths`, and validates query keys/values against `allowedQueryKeys` and nested schemes.
  - `RouteParamValidator` validates dynamic route path parameters before view builders receive them.
- **Inactivity lock (`InactivityLockGate`)**: Supports mobile biometric/PIN resume locking via the `LocalAuthAdapter` interface, configurable `WebInactivityPolicy` (`passThrough` default; opt-in `idleForceRelogin`), and `isBypassActive` so public `/legal/*` routes remain accessible.
- **Screen protection (`ScreenProtectionConfig` & `MethodChannelScreenProtectionService`)**: Defaults to method channel `platform.security/screen_protection` (`setSecureScreen`) and event channel `platform.security/screen_capture`, with no-op fallback on Web and graceful `MissingPluginException` handling on unwired native hosts. Consuming apps pass their own reverse-DNS channel names when needed.
- **URL & input safety**:
  - `SecureUrlHelper` blocks `javascript:`/`data:`, userinfo, and cleartext HTTP in non-debug builds, with optional case-insensitive `allowedHosts` matching before launching via `url_launcher` (`LaunchMode.externalApplication`).
  - `PlatformInputValidators` validates emails, Vietnamese phone/hotlines (`^(?:\+84|0)[1-9]\d{7,9}$`), Vietnamese enterprise tax codes (`MST`: `^\d{10}(-\d{3})?$`), 6-digit TOTP codes, and non-empty trimmed strings.
- **Screened clipboard (`PlatformClipboardService`)**: Re-exported by both `core.dart` and `security.dart`. `DefaultPlatformClipboardService` rejects empty values, JWTs, `Bearer` tokens, API key prefixes (`sk-`, `ghp_`, `github_pat_`), caller-provided `disallowedValues`, and unmasked email/phone patterns on non-prose `ClipboardContentKind` values (`referralCode`, `orderReference`, `paymentReference`, `modelIdentifier`).
- **Cross-platform media export (`DefaultMediaExportService`)**: Re-exported by both `core.dart` and `security.dart`. Uses `file_saver` for `save()`, clipboard copy for copyable payloads, and conditional `share()` routing—`share_plus` on `dart.library.io` (`platform_share_io.dart`) and Web Share API on `dart.library.js_interop` (`platform_share_web.dart`) falling back to clipboard copy for text or browser download via `file_saver` for binary files.
