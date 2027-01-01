# ducdang_platform

Unified, tri-platform (`android`, `ios`, `web`), MIT-licensed Flutter application platform consolidating 8 modular Clean Architecture capabilities in a single package (Dart `>=3.13.0 <4.0.0`, Flutter `>=3.47.0`).

## Included Capabilities

- `package:ducdang_platform/core.dart` — Config/secret guards, vault & storage, Dio/GraphQL networking, logging/tracing/monitoring, `go_router` factory, state primitives (`SafeCubit`, `SafeBloc`, `AsyncViewState`), `ClockProvider`, `Result`.
- `package:ducdang_platform/design_system.dart` (`components.dart`, `layouts.dart`) — Material 3 tokens, `ThemeCubit`, `LocaleCubit`, 5-tier adaptive layouts, accessible `Platform*` widgets.
- `package:ducdang_platform/security.dart` — `InactivityLockGate`, `ScreenProtectionConfig`/`Service`/`Gate`, `SecureUrlHelper`, `PlatformInputValidators`.
- `package:ducdang_platform/auth.dart` — Firebase Auth, single-flight token refresh, cross-tab revocation, TOTP/SMS 2FA, auth guard evaluator & views.
- `package:ducdang_platform/compliance_vn.dart` — 3-state MoIT footer, self-hosted `MoitBadgeButton`, Legal Hub, 7 public disclosure screens.
- `package:ducdang_platform/payments.dart` — Exact integer `Money`, Web checkout (VNPay/SePay/Stripe/custom), `GatewayRedirectValidator`, Web-safe conditional mobile IAP.
- `package:ducdang_platform/notifications.dart` — Transport-agnostic live channel, inbox, preferences, connected devices, FCM SW template.
- `package:ducdang_platform/observability_firebase.dart` — Web-safe opt-in `FirebaseCrashlyticsMonitoringSink` (conditional `dart.library.io` export).
- `package:ducdang_platform/l10n.dart` — Committed unified `DucDangPlatformLocalizations` (EN/VI) with safe English fallback (`resolveDucDangPlatformLocalizations`).

## Installation

### pub.dev

```yaml
dependencies:
  ducdang_platform: ^1.0.1
```

### GitHub Version Tag

```yaml
dependencies:
  ducdang_platform:
    git:
      url: https://github.com/Hanmactu712/ducdang-platform.git
      path: frontend/ducdang_platform
      ref: frontend-v1.0.1
```

## Quick Start

```dart
import 'package:cupertino_ui/cupertino_ui.dart'
    show GlobalCupertinoLocalizations;
import 'package:ducdang_platform/ducdang_platform.dart';
import 'package:flutter_localizations/flutter_localizations.dart'
    show GlobalWidgetsLocalizations;
import 'package:material_ui/material_ui.dart';

class MyApp extends StatelessWidget {
  const MyApp({super.key});

  @override
  Widget build(BuildContext context) {
    return MaterialApp(
      localizationsDelegates: const [
        DucDangPlatformLocalizations.delegate,
        GlobalMaterialLocalizations.delegate,
        GlobalWidgetsLocalizations.delegate,
        GlobalCupertinoLocalizations.delegate,
      ],
      supportedLocales: DucDangPlatformLocalizations.supportedLocales,
      home: const Scaffold(body: Center(child: Text('Ready'))),
    );
  }
}
```

Omitting `DucDangPlatformLocalizations.delegate` or running in an unsupported locale safely falls back to English inside platform widgets.

See [`example/lib/main.dart`](example/lib/main.dart) for a complete runnable example.

## Documentation & License

- Docs: https://hanmactu712.github.io/ducdang-platform/
- Repository: https://github.com/Hanmactu712/ducdang-platform
- License: MIT
