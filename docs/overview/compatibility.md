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
