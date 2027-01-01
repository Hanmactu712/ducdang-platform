# Runnable Samples

Both stacks include standalone reference sample projects that consume the unified packages directly.

## Backend Samples (`backend/samples/`)

- `Sample.Contracts` — Shared integration event & DTO contracts referencing `DucDang.Platform`.
- `Sample.WriteHost` — ASP.NET Core write host demonstrating `AddPlatformHost`, sandbox payments, and Vietnam e-invoicing.
- `Sample.ReadHost` — Read-only HotChocolate GraphQL host.
- `Sample.E2E.Tests` — End-to-end sample tests.
- `appsettings.Base.sample.json` — Sanitized reference configuration template.

```bash
dotnet test backend/samples/Sample.E2E.Tests/Sample.E2E.Tests.csproj -c Release
```

## Flutter Sample (`frontend/samples/flutter_platform_sample/`)

Self-contained Android/iOS/Web sample demonstrating Material 3 theming, locale switching, auth flow, MoIT compliance footer, checkout, and notifications using the single `ducdang_platform` package and `DucDangPlatformLocalizations.delegate`.

```bash
cd frontend/samples/flutter_platform_sample
flutter test
flutter build web --release --no-web-resources-cdn
```
