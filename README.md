# ducdang-platform

Unified, product-agnostic, MIT-licensed application platform distributing **one** public .NET 10 package and **one** public Flutter package from a single repository.

| Stack | Package | Channels | Docs |
| --- | --- | --- | --- |
| Backend (.NET 10) | `DucDang.Platform` | [NuGet.org](https://www.nuget.org/packages/DucDang.Platform) · [GitHub Packages](https://nuget.pkg.github.com/Hanmactu712/index.json) | [Backend Quick Start](https://hanmactu712.github.io/ducdang-platform/quickstart/backend) |
| Frontend (Flutter `>=3.47.0`) | `ducdang_platform` | [pub.dev](https://pub.dev/packages/ducdang_platform) · Git tag `frontend-vX.Y.Z` | [Flutter Quick Start](https://hanmactu712.github.io/ducdang-platform/quickstart/frontend) |

## Repository Layout

- `backend/` — Unified `DucDang.Platform` assembly (12 opt-in capabilities), 9 test projects (including `Testcontainers`), and 4 runnable sample projects.
- `frontend/` — Unified `ducdang_platform` tri-platform package (8 capabilities, committed `DucDangPlatformLocalizations`, `android`/`ios`/`web`), and minimal runnable example app (`frontend/ducdang_platform/example/`).
- `docs/` & `docs-site/` — Curated VitePress documentation portal published to [GitHub Pages](https://hanmactu712.github.io/ducdang-platform/).
- `scripts/` — Cross-platform Node.js verification, coverage, smoke-test, isolation, and release-gate scripts.
- `.github/workflows/` — Least-privilege, SHA-pinned CI, dual-channel release CD, and GitHub Pages workflows.

## Quick Verification

```bash
# Isolation guard
node scripts/check-isolation.mjs

# Backend
dotnet restore backend/DucDang.Platform.sln --locked-mode
dotnet test backend/DucDang.Platform.sln -c Release

# Frontend
flutter analyze --fatal-infos frontend/ducdang_platform
cd frontend/ducdang_platform && flutter test --coverage
```

## License

Licensed under the [MIT License](LICENSE). Copyright (c) 2026 Hanmactu712.

- Repository: https://github.com/Hanmactu712/ducdang-platform
- Issues: https://github.com/Hanmactu712/ducdang-platform/issues
- Documentation: https://hanmactu712.github.io/ducdang-platform/
