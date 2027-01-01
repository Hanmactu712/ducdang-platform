import 'package:cupertino_ui/cupertino_ui.dart'
    show GlobalCupertinoLocalizations;
import 'package:ducdang_platform/ducdang_platform.dart';
import 'package:flutter_localizations/flutter_localizations.dart'
    show GlobalWidgetsLocalizations;
import 'package:material_ui/material_ui.dart';

void main() {
  final sink = FirebaseCrashlyticsMonitoringSink(isWebOverride: true)
    ..addBreadcrumb('example-init');
  debugPrint('Observability sink ready: ${sink.runtimeType}');

  runApp(const DucDangPlatformExampleApp());
}

/// Minimal example app showcasing `ducdang_platform` theming, localizations,
/// design system widgets, and exact integer [Money] formatting.
class DucDangPlatformExampleApp extends StatelessWidget {
  /// Creates a [DucDangPlatformExampleApp].
  const new({super.key});

  @override
  Widget build(BuildContext context) {
    const amount = Money(minorUnits: 199000, currencyCode: 'VND', scale: 0);

    return MaterialApp(
      title: 'ducdang_platform Example',
      theme: ThemeFactory.buildLight(),
      darkTheme: ThemeFactory.buildDark(),
      localizationsDelegates: const [
        DucDangPlatformLocalizations.delegate,
        GlobalMaterialLocalizations.delegate,
        GlobalWidgetsLocalizations.delegate,
        GlobalCupertinoLocalizations.delegate,
      ],
      supportedLocales: DucDangPlatformLocalizations.supportedLocales,
      home: Builder(
        builder: (context) {
          final l10n = resolveDucDangPlatformLocalizations(context);
          return Scaffold(
            appBar: AppBar(title: Text(l10n.authSignInTitle)),
            body: Center(
              child: ConstrainedBox(
                constraints: const BoxConstraints(maxWidth: 420),
                child: Padding(
                  padding: const EdgeInsets.all(16),
                  child: PlatformCard(
                    child: Column(
                      mainAxisSize: MainAxisSize.min,
                      crossAxisAlignment: CrossAxisAlignment.stretch,
                      children: [
                        const Text(
                          'ducdang_platform',
                          style: TextStyle(
                            fontSize: 20,
                            fontWeight: FontWeight.w600,
                          ),
                        ),
                        const SizedBox(height: 8),
                        const MoneyText(money: amount),
                        const SizedBox(height: 16),
                        PlatformButton(
                          label: l10n.designConfirmAction,
                          onPressed: () {
                            PlatformSnackBar.show(
                              context,
                              'Ready with ${amount.toDecimalString()} ${amount.currencyCode}',
                            );
                          },
                        ),
                      ],
                    ),
                  ),
                ),
              ),
            ),
          );
        },
      ),
    );
  }
}
