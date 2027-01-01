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

## Flutter Example (`frontend/ducdang_platform/example/`)

Minimal runnable example (`DucDangPlatformExampleApp`) demonstrating `ThemeFactory` light/dark theming, `DucDangPlatformLocalizations.delegate` with `resolveDucDangPlatformLocalizations` fallback, `PlatformCard`/`PlatformButton`/`PlatformSnackBar`, exact integer `Money`/`MoneyText` formatting, and Web-safe `FirebaseCrashlyticsMonitoringSink`.

```bash
cd frontend/ducdang_platform/example
flutter pub get
flutter analyze
flutter run
```
