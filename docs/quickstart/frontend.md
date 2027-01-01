# Flutter Quick Start (`ducdang_platform`)

Install `ducdang_platform` from either **pub.dev** or a pinned **GitHub release tag**.

## 1. Install

### pub.dev

```yaml
dependencies:
  ducdang_platform: ^1.0.0
```

### GitHub Version Tag

```yaml
dependencies:
  ducdang_platform:
    git:
      url: https://github.com/Hanmactu712/ducdang-platform.git
      path: frontend/ducdang_platform
      ref: frontend-v1.0.0
```

## 2. Wire Unified Localizations (Optional — Safe English Fallback)

`ducdang_platform` ships committed generated localizations (`synthetic-package: false`). You never need to run `gen-l10n`.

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

Omitting `DucDangPlatformLocalizations.delegate` or activating an unsupported locale safely falls back to English inside platform widgets via `resolveDucDangPlatformLocalizations(context)`.

## 3. Modular Entrypoints

Import `package:ducdang_platform/ducdang_platform.dart` for all 8 capabilities, or opt into targeted barrels such as `core.dart`, `design_system.dart`, `auth.dart`, `payments.dart`, or `observability_firebase.dart`.
