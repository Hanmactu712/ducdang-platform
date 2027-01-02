# Compatibility Matrix

| Stack | Runtime / SDK Floor | Supported Platforms | License |
| --- | --- | --- | --- |
| `DucDang.Platform` | `.NET 10.0` (`net10.0`, `Microsoft.AspNetCore.App`) | Linux, Windows, macOS (RID-agnostic) | MIT |
| `ducdang_platform` | Dart `>=3.13.0 <4.0.0`, Flutter `>=3.47.0` | `android`, `ios`, `web` | MIT |

## Backend Capability Inventory (12)

1. `DucDang.Platform.Primitives`
2. `DucDang.Platform.Hosting`
3. `DucDang.Platform.Read.GraphQL`
4. `DucDang.Platform.Messaging`
5. `DucDang.Platform.Messaging.Aws`
6. `DucDang.Platform.Messaging.Gcp`
7. `DucDang.Platform.Secrets.Aws`
8. `DucDang.Platform.Secrets.Gcp`
9. `DucDang.Platform.Storage.S3`
10. `DucDang.Platform.Storage.Firebase`
11. `DucDang.Platform.Payments`
12. `DucDang.Platform.Accounting.Vietnam`

## Flutter Capability Inventory (8)

1. `core.dart`
2. `design_system.dart` (`components.dart`, `layouts.dart`)
3. `security.dart`
4. `auth.dart`
5. `compliance_vn.dart`
6. `payments.dart`
7. `notifications.dart`
8. `observability_firebase.dart` (Web-safe conditional `dart.library.io` export)

Additional convenience barrels: `ducdang_platform.dart` (umbrella) and `l10n.dart` (committed EN/VI `DucDangPlatformLocalizations` with safe English fallback).

### Key Frontend Package Dependencies

| Package | Constraint | Role |
| --- | --- | --- |
| `material_ui` / `cupertino_ui` | `^1.14.0` / `^1.1.8` | Standalone Material 3 & Cupertino UI libraries (replacing SDK `flutter/material.dart` / `flutter/cupertino.dart`) |
| `go_router` | `^18.2.1` | Declarative routing factory & modules |
| `flutter_bloc` | `^9.1.1` | `SafeCubit` / `SafeBloc` state management |
| `dio` | `^5.8.0+1` | REST HTTP client & interceptors |
| `flutter_secure_storage` / `shared_preferences` | `^11.2.0` / `^2.5.5` | Secure vault & lightweight preferences |
| `share_plus` / `file_saver` / `web` | `^13.3.1` / `^0.9.1` / `^1.1.0` | Conditional IO (`share_plus`) & Web Share API / download export |
| `flutter_markdown_plus` | `^2.0.2` | Sanitized Markdown legal disclosure rendering |
| `firebase_auth` | `^7.0.0` | Authentication & MFA datasource |
| `firebase_crashlytics` | `^6.0.0` | Opt-in mobile crash reporting (isolated via `dart.library.io`) |
| `in_app_purchase` | `^3.2.1` | Mobile IAP adapter (isolated via `dart.library.io`) |
| `very_good_analysis` (dev) | `^11.1.0` | Strict static analysis baseline |
