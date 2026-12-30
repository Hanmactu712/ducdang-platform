# Changelog

All notable changes to `ducdang_platform` are documented in this file.

The format follows [Keep a Changelog](https://keepachangelog.com/en/1.1.0/), and this project adheres to [Semantic Versioning](https://semver.org/spec/v2.0.0.html).

## [Unreleased]

- Ready for initial `1.0.0` public release PR.

## [0.0.0-dev] - 2026-12-30

- Bootstrapped unified tri-platform `ducdang_platform` (`android`, `ios`, `web`) consolidating 8 modular Flutter capabilities.
- Pruned 10 unused dependencies and isolated `firebase_crashlytics` behind `dart.library.io` conditional exports for Web compatibility.
- Merged 6 EN/VI localization bundles (50 capability-prefixed keys) into committed `DucDangPlatformLocalizations` (`synthetic-package: false`) with safe English fallback.
- Bundled self-hosted `moit_badge.png` and `firebase-messaging-sw.template.js` under `ducdang_platform`.
