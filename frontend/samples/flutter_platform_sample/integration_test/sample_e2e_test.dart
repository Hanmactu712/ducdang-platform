import 'package:flutter_platform_sample/app/sample_app.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:integration_test/integration_test.dart';

void main() {
  IntegrationTestWidgetsFlutterBinding.ensureInitialized();

  testWidgets('boots sample home and opens public /legal/terms route', (
    tester,
  ) async {
    await tester.pumpWidget(const SampleApp());
    await tester.pumpAndSettle();

    expect(find.text('Self-Contained Sandbox Starter'), findsOneWidget);
    await tester.tap(find.text('View Terms (Public)'));
    await tester.pumpAndSettle();

    expect(find.text('General Terms'), findsWidgets);
  });
}
