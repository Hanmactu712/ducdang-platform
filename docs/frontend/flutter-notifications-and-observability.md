# Core Flutter Notifications & Observability

> **Status**: Active · **Owner**: Platform / SRE · **Last updated**: 2026-12-27 · **Related**: [ADR-061-01](/architecture/adrs/ADR-061-01-core-flutter-platform), Contract: Notifications & Observability

## Transport-Agnostic Notifications (`ducdang_platform/notifications.dart`)

- `NotificationLiveChannel` exposes `Stream<NotificationEvent> watchEvents()` with zero `graphql_flutter` dependency.
- `UnreadCountCubit` applies live deltas while connected and automatically falls back to bounded polling on stream disconnect without showing error dialogs, resuming live mode on `NotificationEventKind.reconnected`.
- `NotificationCenterCubit` & `ConnectedDevicesCubit` perform optimistic updates with automatic rollback on failure.
- `NotificationPreferencesCubit` locks `isMandatory == true` categories ON.
- `PushRegistrationCubit` degrades gracefully when browser APIs are unsupported or permission is denied, and stores sanitized deep-link routes in `DeferredDeepLinkStore` on unauthenticated taps.
- Parameterized Web Push service worker template lives at `apps/platform/ducdang_platform/notifications.dart/assets/web/firebase-messaging-sw.template.js` (`__FIREBASE_SDK_PATH__`, `__FIREBASE_CONFIG_JSON__`, `__DEFAULT_TITLE__`, `__DEFAULT_BODY__`, `__ICON_PATH__`, `__ROUTE_MAP_JSON__`).

## Redacted Logging, Tracing & Monitoring (`ducdang_platform/core.dart` + `ducdang_platform/observability_firebase.dart`)

- `PiiSanitizer` redacts emails, phone numbers, Bearer JWTs, OTP codes, and secret map keys across logs and crash reports (`<= 1 ms` p95 overhead benchmarked).
- `PlatformLogger` dispatches to `ConsoleLogSink` and `RingBufferLogSink` (`capacity = 200`), keeping all `dart:developer.log` calls isolated.
- `MonitoringFacade` fans sanitized errors, events, and breadcrumbs to `ConsoleMonitoringSink`, `RingBufferMonitoringSink`, `HttpOtlpMonitoringSink` (HTTPS enforced in release), and opt-in mobile `FirebaseCrashlyticsMonitoringSink` (`!kIsWeb`).
