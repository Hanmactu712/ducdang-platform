# Core Flutter Notifications & Observability

> **Status**: Active · **Owner**: Platform / SRE · **Last updated**: 2027-01-01 · **Related**: [ADR-061-01](/architecture/adrs/ADR-061-01-core-flutter-platform), [Core Architecture](/frontend/flutter-core-architecture)

## Transport-Agnostic Notifications (`ducdang_platform/notifications.dart`)

- **`NotificationLiveChannel`**: Exposes `Stream<NotificationEvent> watchEvents()` with zero `graphql_flutter` dependency.
- **`UnreadCountCubit`**: Applies live unread deltas (or increments on `NotificationEventKind.created`), automatically falls back to bounded polling (default `pollingInterval = 30 seconds`) on stream error or completion without showing error dialogs, and resumes live mode on `NotificationEventKind.reconnected`.
- **`NotificationCenterCubit` & `ConnectedDevicesCubit`**: Perform optimistic updates with automatic rollback on failure.
- **`NotificationPreferencesCubit`**: Locks `isMandatory == true` categories ON.
- **`PushRegistrationCubit`**: Degrades gracefully when browser APIs are unsupported or permission is denied, and stores sanitized deep-link routes in `DeferredDeepLinkStore` on unauthenticated taps.
- **Route module (`NotificationsRouteModule`)**: Exposes inbox (`/notifications`), optional preferences (`/settings/notifications`), and optional connected devices (`/settings/devices`) routes (paths are configurable).
- **Web Push service worker template**: Shipped as a package asset at `frontend/ducdang_platform/assets/web/firebase-messaging-sw.template.js` with placeholders `__FIREBASE_SDK_PATH__`, `__FIREBASE_CONFIG_JSON__`, `__DEFAULT_TITLE__`, `__DEFAULT_BODY__`, `__ICON_PATH__`, and `__ROUTE_MAP_JSON__`.

## Redacted Logging, Tracing & Monitoring (`core.dart` + `observability_firebase.dart`)

- **`PiiSanitizer`**: Redacts Bearer tokens, JWTs, emails, phone numbers, OTP/TOTP/PIN codes, payment secret prefixes (`sk_live_`, `sk_test_`, `pk_live_`, `pk_test_`, `rk_live_`, `whsec_`, `acct_`), and sensitive map keys (exact keys such as `password`, `token`, `authorization`, `jwt`, `secret`, `api_key`, `otp`, plus `*_secret`, `secret_*`, and `*private_key*` substrings) recursively across logs and monitoring payloads. Benchmarked at `<= 1 ms` p95 overhead in `test/core/observability_overhead_benchmark_test.dart`.
- **`PlatformLogger`**: Dispatches to `ConsoleLogSink` and `RingBufferLogSink` (default `capacity = 200`), keeping logging decoupled from application code.
- **`MonitoringFacade`**: Fans sanitized errors, events, breadcrumbs, and pseudonymous user IDs to any combination of:
  - `ConsoleMonitoringSink`
  - `RingBufferMonitoringSink` (default `capacity = 200`)
  - `HttpOtlpMonitoringSink` (transport-agnostic `OtlpPayloadSender`; enforces `https://` in non-debug builds, retains up to 50 breadcrumbs, and sanitizes all fields via `PiiSanitizer`)
  - `FirebaseCrashlyticsMonitoringSink` (`ducdang_platform/observability_firebase.dart`): opt-in mobile sink backed by conditional `dart.library.io` `CrashlyticsDelegate` exports (`firebase_crashlytics_delegate_io.dart` vs `firebase_crashlytics_delegate_stub.dart`). Strictly no-op on Web (and supports `isWebOverride` for unit tests and demos).
- **W3C trace context & observers**: `TraceContextGenerator`, `PlatformBlocObserver`, `PlatformNavigationObserver`, and `TelemetryInterceptor` attach trace context headers (`traceparent`, `X-Correlation-Id`, `X-Client-Platform`) across REST (`ApiClient`) and GraphQL (`PlatformGraphQlClient`) calls.
