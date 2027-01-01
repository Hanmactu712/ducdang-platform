# Architecture Overview

`ducdang-platform` consolidates 12 backend capabilities into **one** single-assembly .NET 10 NuGet package (`DucDang.Platform`) and 8 Flutter capabilities into **one** tri-platform Dart/Flutter package (`ducdang_platform`).

```mermaid
flowchart LR
  subgraph Apps["Consuming Applications"]
    API["ASP.NET Core Services"]
    UI["Flutter Mobile & Web Apps"]
  end
  subgraph Platform["ducdang-platform (MIT)"]
    BE["DucDang.Platform (.NET 10)
12 opt-in capabilities"]
    FE["ducdang_platform (Flutter)
8 opt-in capabilities"]
  end
  subgraph Channels["Dual Distribution Channels"]
    NUGET["NuGet.org / GitHub Packages"]
    PUB["pub.dev / Git tag frontend-vX.Y.Z"]
  end
  API --> NUGET --> BE
  UI --> PUB --> FE
```

## Design Principles

- **One package per stack**: Eliminates multi-package version skew while preserving opt-in capability composition.
- **Clean Architecture enforced automatically**: Namespace-level `NetArchTest` isolates `DucDang.Platform.Primitives`, and Flutter import tests isolate `domain`, `data`, and `presentation`.
- **Zero-config safe startup**: Backend options provide safe C# defaults with no external `appsettings.Base.json` required; Flutter widgets safely fall back to English if `DucDangPlatformLocalizations.delegate` is omitted.
