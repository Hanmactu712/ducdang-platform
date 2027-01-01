import 'package:ducdang_platform/core.dart';
import 'package:ducdang_platform/design_system.dart';
import 'package:flutter_bloc/flutter_bloc.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:material_ui/material_ui.dart';

void main() {
  testWidgets('renders Platform* catalog widgets and snack bar', (
    tester,
  ) async {
    await tester.pumpWidget(
      MaterialApp(
        theme: ThemeFactory.buildLight(
          brand: const BrandThemeConfig(
            brandName: 'Acme',
            primaryColor: Color(0xFF2563EB),
          ),
        ),
        home: Scaffold(
          body: SingleChildScrollView(
            child: Column(
              children: [
                const PlatformBanner(
                  message: 'Info banner',
                ),
                const PlatformBanner(
                  message: 'Warning banner',
                  tone: PlatformBannerTone.warning,
                ),
                const PlatformBanner(
                  message: 'Danger banner',
                  tone: PlatformBannerTone.danger,
                ),
                const PlatformBanner(
                  message: 'Success banner',
                  tone: PlatformBannerTone.success,
                ),
                const PlatformCard(child: Text('Card body')),
                PlatformCopyableCodeRow(
                  label: 'Code',
                  value: 'ABC-123',
                  onCopy: (_) async {},
                ),
                const PlatformEmptyState(
                  icon: Icons.inbox,
                  title: 'Empty',
                  subtitle: 'Nothing here',
                ),
                const PlatformQrTile(data: 'https://example.com'),
                const PlatformStatusBadge(
                  label: 'Active',
                  color: Colors.green,
                ),
                const SizedBox(
                  height: 200,
                  child: PlatformSystemFallbackView(
                    title: '404',
                    message: 'Not found',
                  ),
                ),
                PlatformTextField(
                  controller: TextEditingController(),
                  label: 'Email',
                ),
                PlatformAsyncStateView<String>(
                  state: const AsyncViewState<String>(
                    status: AsyncStatus.loading,
                  ),
                  builder: (_, data) => Text(data),
                ),
                PlatformAsyncStateView<String>(
                  state: const AsyncViewState<String>(
                    status: AsyncStatus.empty,
                  ),
                  builder: (_, data) => Text(data),
                ),
                PlatformAsyncStateView<String>(
                  state: const AsyncViewState<String>(
                    status: AsyncStatus.failure,
                    errorMessage: 'Oops',
                  ),
                  onRetry: () {},
                  builder: (_, data) => Text(data),
                ),
                PlatformAsyncStateView<String>(
                  state: const AsyncViewState<String>(
                    status: AsyncStatus.success,
                    data: 'Loaded',
                  ),
                  builder: (_, data) => Text(data),
                ),
                const SettingsSection(
                  title: 'General',
                  children: [Text('Row 1')],
                ),
                Builder(
                  builder: (context) => TextButton(
                    onPressed: () => PlatformSnackBar.show(
                      context,
                      'Saved',
                    ),
                    child: const Text('Show Snack'),
                  ),
                ),
              ],
            ),
          ),
        ),
      ),
    );
    expect(find.text('Card body'), findsOneWidget);
    expect(find.text('ABC-123'), findsOneWidget);
    expect(find.text('Active'), findsOneWidget);
    expect(find.text('Loaded'), findsOneWidget);
    await tester.ensureVisible(find.text('Show Snack'));
    await tester.tap(find.text('Show Snack'));
    await tester.pump();
    expect(find.text('Saved'), findsOneWidget);
  });

  testWidgets(
    'renders AppearanceSettingsView and remaining canonical layouts',
    (tester) async {
      tester.view.physicalSize = const Size(1280, 1200);
      tester.view.devicePixelRatio = 1.0;
      addTearDown(tester.view.resetPhysicalSize);
      addTearDown(tester.view.resetDevicePixelRatio);
      await tester.pumpWidget(
        MultiBlocProvider(
          providers: [
            BlocProvider(create: (_) => ThemeCubit()),
            BlocProvider(create: (_) => LocaleCubit()),
          ],
          child: const MaterialApp(
            home: Scaffold(
              body: SingleChildScrollView(
                child: Column(
                  children: [
                    SizedBox(
                      height: 220,
                      child: AppearanceSettingsView(),
                    ),
                    SizedBox(
                      height: 220,
                      child: CanonicalListDetailLayout(
                        listPane: Text('List'),
                        detailPane: Text('Detail'),
                      ),
                    ),
                    SizedBox(
                      height: 220,
                      child: CanonicalSplitAuthLayout(
                        brandPanel: Text('Brand'),
                        form: Text('Form'),
                      ),
                    ),
                    SizedBox(
                      height: 220,
                      child: CanonicalThreePaneCanvas(
                        leftPane: Text('Nav'),
                        centerPane: Text('Center'),
                        rightPane: Text('Inspect'),
                      ),
                    ),
                  ],
                ),
              ),
            ),
          ),
        ),
      );
      expect(find.text('List'), findsOneWidget);
      expect(find.text('Form'), findsOneWidget);
      expect(find.text('Center'), findsOneWidget);
    },
  );

  testWidgets(
    'covers PlatformButton variants and PlatformSemanticColors extension',
    (tester) async {
      final light = ThemeFactory.buildLight(
        brand: const BrandThemeConfig(
          brandName: 'Acme',
          primaryColor: Color(0xFF0F766E),
        ),
      );
      final semantic = light.extension<PlatformSemanticColors>()!;
      expect(semantic.copyWith().success, semantic.success);
      expect(semantic.lerp(semantic, 0.5).warning, semantic.warning);

      await tester.pumpWidget(
        MaterialApp(
          theme: light,
          home: Scaffold(
            body: Column(
              children: [
                PlatformButton(
                  label: 'Primary',
                  onPressed: () {},
                ),
                PlatformButton(
                  label: 'Secondary',
                  variant: PlatformButtonVariant.secondary,
                  onPressed: () {},
                ),
                PlatformButton(
                  label: 'Text',
                  variant: PlatformButtonVariant.text,
                  onPressed: () {},
                ),
                PlatformButton(
                  label: 'Loading',
                  isLoading: true,
                  onPressed: () {},
                ),
              ],
            ),
          ),
        ),
      );
      expect(find.text('Primary'), findsOneWidget);
      expect(find.text('Secondary'), findsOneWidget);
      expect(find.text('Text'), findsOneWidget);
    },
  );
}
