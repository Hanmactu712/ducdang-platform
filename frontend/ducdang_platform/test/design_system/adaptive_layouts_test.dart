import 'package:ducdang_platform/layouts.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:material_ui/material_ui.dart';

void main() {
  const widths = <double>[360, 700, 1000, 1300, 1700];

  test('WindowSizeClass classifies all 5 canonical breakpoints', () {
    expect(Breakpoints.classify(360), WindowSizeClass.compact);
    expect(Breakpoints.classify(700), WindowSizeClass.medium);
    expect(Breakpoints.classify(1000), WindowSizeClass.expanded);
    expect(Breakpoints.classify(1300), WindowSizeClass.large);
    expect(Breakpoints.classify(1700), WindowSizeClass.extraLarge);
  });

  for (final width in widths) {
    testWidgets('canonical layouts render without overflow at ${width}dp', (
      tester,
    ) async {
      tester.view.physicalSize = Size(width, 900);
      tester.view.devicePixelRatio = 1.0;
      addTearDown(tester.view.resetPhysicalSize);
      addTearDown(tester.view.resetDevicePixelRatio);

      await tester.pumpWidget(
        MaterialApp(
          home: AdaptiveScaffold(
            destinations: const [
              AdaptiveDestination(icon: Icons.home, label: 'Home'),
              AdaptiveDestination(icon: Icons.wallet, label: 'Wallet'),
            ],
            selectedIndex: 0,
            onDestinationSelected: (_) {},
            drawerLegalFooter: const Text('Legal'),
            railLegalAction: const Icon(Icons.gavel),
            body: const CanonicalConstrainedFeed(
              children: [Text('Feed item')],
            ),
          ),
        ),
      );
      await tester.pump();
      expect(tester.takeException(), isNull);
    });
  }
}
