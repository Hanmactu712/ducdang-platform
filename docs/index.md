---
layout: home

hero:
  name: ducdang-platform
  text: Unified .NET 10 & Flutter Application Platform
  tagline: Single public package per stack. Opt-in Clean Architecture. Zero vendor lock-in. MIT licensed.
  actions:
    - theme: brand
      text: Backend Quick Start
      link: /quickstart/backend
    - theme: alt
      text: Flutter Quick Start
      link: /quickstart/frontend
    - theme: alt
      text: GitHub
      link: https://github.com/Hanmactu712/ducdang-platform

features:
  - title: DucDang.Platform (.NET 10)
    details: 12 modular opt-in backend capabilities in one NU5104-clean assembly with namespace-level NetArchTest isolation.
  - title: ducdang_platform (Flutter)
    details: 8 tri-platform (Android, iOS, Web) capabilities with committed EN/VI localizations and safe English fallback.
  - title: Automated Dual-Channel Releases
    details: Independent SemVer releases to NuGet.org / GitHub Packages and pub.dev OIDC / versioned Git tags.
---

<script setup>
import { data as versions } from './versions.data.ts';
</script>

## Current Package Versions

| Stack | Package | Current Version | External API Docs |
| --- | --- | --- | --- |
| Backend (`.NET 10`) | `DucDang.Platform` | `{{ versions.backend }}` | [NuGet.org](https://www.nuget.org/packages/DucDang.Platform) (XML IntelliSense bundled) |
| Frontend (`Flutter >=3.47.0`) | `ducdang_platform` | `{{ versions.frontend }}` | [pub.dev dartdoc](https://pub.dev/documentation/ducdang_platform/latest/) |
