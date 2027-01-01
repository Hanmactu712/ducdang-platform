import 'package:flutter_platform_sample/app/sample_app.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:material_ui/material_ui.dart';

void main() {
  testWidgets('SampleApp boots self-contained and opens public legal terms', (
    tester,
  ) async {
    await tester.pumpWidget(const SampleApp());
    await tester.pumpAndSettle();

    expect(find.text('Self-Contained Sandbox Starter'), findsOneWidget);
    expect(find.text('Sample Technology LLC'), findsOneWidget);

    await tester.tap(find.text('View Terms (Public)'));
    await tester.pumpAndSettle();
    expect(find.text('General Terms'), findsWidgets);
  });

  testWidgets(
    'SampleApp switches theme/locale, opens checkout, and restores deferred route after sign-in',
    (tester) async {
      await tester.pumpWidget(const SampleApp());
      await tester.pumpAndSettle();

      await tester.tap(find.byTooltip('Toggle theme'));
      await tester.tap(find.byTooltip('Switch language'));
      await tester.pumpAndSettle();

      await tester.tap(find.text('Sandbox Checkout'));
      await tester.pumpAndSettle();
      expect(find.text('Review your order'), findsOneWidget);
      await tester.tap(find.byType(CheckboxListTile));
      await tester.pump();
      await tester.tap(find.text('Place order'));
      await tester.pumpAndSettle();
      expect(find.textContaining('Bank:'), findsOneWidget);

      await tester.tap(find.byIcon(Icons.arrow_back).first);
      await tester.pumpAndSettle();
      await tester.tap(find.text('Sandbox Sign In'));
      await tester.pumpAndSettle();
      await tester.tap(find.text('Sign in').last);
      await tester.pumpAndSettle();
      expect(find.text('Notifications Inbox'), findsOneWidget);
    },
  );
}
