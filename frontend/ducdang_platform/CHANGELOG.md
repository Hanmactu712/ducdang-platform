# Changelog

All notable changes to `ducdang_platform` are documented in this file.

The format follows [Keep a Changelog](https://keepachangelog.com/en/1.1.0/), and this project adheres to [Semantic Versioning](https://semver.org/spec/v2.0.0.html).

## [Unreleased]

## [1.0.1] - 2027-01-01

- Added conditional platform media sharing in `DefaultMediaExportService` (`platform_share_io.dart` via `share_plus`, `platform_share_web.dart` via Web Share API with clipboard/download fallback, and `platform_share_stub.dart`).
- Upgraded dependencies: `go_router` (`^18.2.1`), `flutter_secure_storage` (`^11.2.0`), `share_plus` (`^13.3.1`), `file_saver` (`^0.9.1`), `flutter_markdown_plus` (`^2.0.2`), and `very_good_analysis` (`^11.1.0`), with matching static-analysis and Dart 3.13 syntax updates.
- Shortened package description to meet pub.dev length guidelines and added `example/pubspec.lock` to `.pubignore`.
- Consolidated the runnable Flutter showcase into `frontend/ducdang_platform/example/` (replacing `frontend/samples/flutter_platform_sample/`), scaffolded its `web/` target, and updated CI/CD workflows and license verification accordingly.

## [1.0.0] - 2027-01-01

- Initial public release of unified tri-platform `ducdang_platform` (`android`, `ios`, `web`) targeting Dart `>=3.13.0 <4.0.0` and Flutter `>=3.47.0`, consolidating 8 modular Clean Architecture capabilities (`core`, `design_system`, `security`, `auth`, `compliance_vn`, `payments`, `notifications`, `observability_firebase`).
- Committed unified EN/VI `DucDangPlatformLocalizations` (`synthetic-package: false`) with safe English fallback via `resolveDucDangPlatformLocalizations`.
- Web-safe conditional `dart.library.io` exports isolating `firebase_crashlytics` and mobile IAP from Web builds.
- Material 3 design system tokens, adaptive layouts, accessible `Platform*` widgets, Firebase Auth with MFA and single-flight refresh, MoIT compliance widgets with self-hosted `moit_badge.png`, and FCM service worker template.

## [0.0.0-dev] - 2026-12-30

- Bootstrapped unified tri-platform `ducdang_platform` (`android`, `ios`, `web`) consolidating 8 modular Flutter capabilities.
- Pruned 10 unused dependencies and isolated `firebase_crashlytics` behind `dart.library.io` conditional exports for Web compatibility.
- Merged 6 EN/VI localization bundles (50 capability-prefixed keys) into committed `DucDangPlatformLocalizations` (`synthetic-package: false`) with safe English fallback.
- Bundled self-hosted `moit_badge.png` and `firebase-messaging-sw.template.js` under `ducdang_platform`.
