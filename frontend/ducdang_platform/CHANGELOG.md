# Changelog

All notable changes to `ducdang_platform` are documented in this file.

The format follows [Keep a Changelog](https://keepachangelog.com/en/1.1.0/), and this project adheres to [Semantic Versioning](https://semver.org/spec/v2.0.0.html).

## [Unreleased]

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
