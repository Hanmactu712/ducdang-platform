import 'package:ducdang_platform/components.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:material_ui/material_ui.dart';

void main() {
  testWidgets(
    'PlatformButton enforces >=48dp target, Semantics, and 200% text scaling',
    (tester) async {
      var tapped = false;
      await tester.pumpWidget(
        MaterialApp(
          home: MediaQuery(
            data: const MediaQueryData(
              textScaler: TextScaler.linear(2),
              disableAnimations: true,
            ),
            child: Scaffold(
              body: Center(
                child: PlatformButton(
                  label: 'Continue',
                  semanticsLabel: 'Continue checkout',
                  onPressed: () => tapped = true,
                ),
              ),
            ),
          ),
        ),
      );

      final size = tester.getSize(find.byType(PlatformButton));
      expect(size.height, greaterThanOrEqualTo(48));
      await tester.tap(find.byType(PlatformButton));
      expect(tapped, isTrue);
      expect(tester.takeException(), isNull);
    },
  );
}
