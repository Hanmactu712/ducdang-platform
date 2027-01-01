import 'package:ducdang_platform/ducdang_platform.dart';
import 'package:go_router/go_router.dart';
import 'package:material_ui/material_ui.dart';

import '../showcase_services.dart';
import '../widgets/showcase_section.dart';

/// Showcases `design_system.dart`, `components.dart`, `layouts.dart`, and `l10n.dart`.
class DesignSystemPage extends StatefulWidget {
  /// Creates a [DesignSystemPage].
  const new({required this.services, super.key});

  /// Shared sandbox services.
  final ShowcaseServices services;

  @override
  State<DesignSystemPage> createState() => _DesignSystemPageState();
}

class _DesignSystemPageState extends State<DesignSystemPage> {
  AsyncStatus _asyncStatus = AsyncStatus.success;
  bool _buttonLoading = false;
  final TextEditingController _textController = TextEditingController(
    text: 'DucDang Platform',
  );
  String? _fieldError;
  int _selectedListItem = 0;

  @override
  void dispose() {
    _textController.dispose();
    super.dispose();
  }

  @override
  Widget build(BuildContext context) {
    final theme = Theme.of(context);
    final semantic =
        theme.extension<PlatformSemanticColors>() ??
        PlatformSemanticColors.light;
    final brand = theme.extension<PlatformBrandExtension>();
    final l10n = resolveDucDangPlatformLocalizations(context);

    return CanonicalConstrainedFeed(
      maxWidth: 1080,
      children: [
        // 1. Design tokens
        ShowcaseSection(
          title: 'Design Tokens & Brand Extension',
          subtitle:
              'PlatformColors, PlatformSemanticColors, PlatformSpacing, '
              'PlatformRadii, PlatformFonts, MotionTokens, and BrandThemeConfig.',
          barrelTag: 'design_system.dart',
          child: Column(
            crossAxisAlignment: CrossAxisAlignment.start,
            children: [
              Wrap(
                spacing: PlatformSpacing.sm,
                runSpacing: PlatformSpacing.sm,
                children: [
                  _ColorSwatch('Primary', theme.colorScheme.primary),
                  _ColorSwatch('Secondary', theme.colorScheme.secondary),
                  _ColorSwatch('Success', semantic.success),
                  _ColorSwatch('Warning', semantic.warning),
                  _ColorSwatch('Danger', semantic.danger),
                  _ColorSwatch('Info', semantic.info),
                ],
              ),
              const SizedBox(height: PlatformSpacing.md),
              ShowcaseKeyValue(
                label: 'Brand Name',
                value: brand?.brandName ?? 'Platform',
              ),
              const ShowcaseKeyValue(
                label: 'Spacing Scale',
                value: 'xs=4, sm=8, md=12, lg=16, xl=24, xxl=32, touch=48',
                monospace: true,
              ),
              const ShowcaseKeyValue(
                label: 'Radii Scale',
                value: 'sm=8, md=12, lg=16, pill=999',
                monospace: true,
              ),
              ShowcaseKeyValue(
                label: 'Motion (Resolved)',
                value:
                    'fast=${MotionTokens.resolve(context, MotionTokens.fast).inMilliseconds}ms, '
                    'standard=${MotionTokens.resolve(context, MotionTokens.standard).inMilliseconds}ms, '
                    'emphasized=${MotionTokens.resolve(context, MotionTokens.emphasized).inMilliseconds}ms',
                monospace: true,
              ),
              const SizedBox(height: PlatformSpacing.sm),
              Wrap(
                spacing: PlatformSpacing.sm,
                runSpacing: PlatformSpacing.sm,
                children: [
                  for (final color in const <Color>[
                    PlatformColors.primary,
                    PlatformColors.secondary,
                    Color(0xFF7C3AED),
                    Color(0xFFEA580C),
                  ])
                    ChoiceChip(
                      label: Text(
                        '#${color.toARGB32().toRadixString(16).substring(2).toUpperCase()}',
                      ),
                      selected: false,
                      onSelected: (_) =>
                          widget.services.themeCubit.setSeedColor(color),
                    ),
                ],
              ),
            ],
          ),
        ),
        const SizedBox(height: PlatformSpacing.lg),

        // 2. Buttons & Badges & SnackBars
        ShowcaseSection(
          title: 'PlatformButton, PlatformStatusBadge & PlatformSnackBar',
          subtitle:
              'All button variants, loading states, and accessible badges.',
          barrelTag: 'components.dart',
          trailing: Row(
            mainAxisSize: MainAxisSize.min,
            children: [
              const Text('Loading'),
              Switch(
                value: _buttonLoading,
                onChanged: (v) => setState(() => _buttonLoading = v),
              ),
            ],
          ),
          child: Column(
            crossAxisAlignment: CrossAxisAlignment.start,
            children: [
              Wrap(
                spacing: PlatformSpacing.sm,
                runSpacing: PlatformSpacing.sm,
                children: [
                  PlatformButton(
                    label: l10n.designConfirmAction,
                    icon: Icons.check_circle_outline,
                    isLoading: _buttonLoading,
                    onPressed: () => PlatformSnackBar.show(
                      context,
                      'Primary action triggered (${l10n.designConfirmAction})',
                    ),
                  ),
                  PlatformButton(
                    label: 'Secondary',
                    variant: PlatformButtonVariant.secondary,
                    icon: Icons.layers_outlined,
                    isLoading: _buttonLoading,
                    onPressed: () => PlatformSnackBar.show(
                      context,
                      'Secondary action triggered',
                    ),
                  ),
                  PlatformButton(
                    label: 'Text',
                    variant: PlatformButtonVariant.text,
                    isLoading: _buttonLoading,
                    onPressed: () => PlatformSnackBar.show(
                      context,
                      'Text action triggered',
                    ),
                  ),
                  PlatformButton(
                    label: 'Danger',
                    variant: PlatformButtonVariant.danger,
                    icon: Icons.delete_outline,
                    isLoading: _buttonLoading,
                    onPressed: () => PlatformSnackBar.show(
                      context,
                      'Danger action triggered',
                    ),
                  ),
                ],
              ),
              const SizedBox(height: PlatformSpacing.md),
              Wrap(
                spacing: PlatformSpacing.sm,
                runSpacing: PlatformSpacing.sm,
                children: [
                  PlatformStatusBadge(label: 'Active', color: semantic.success),
                  PlatformStatusBadge(
                    label: 'Pending',
                    color: semantic.warning,
                  ),
                  PlatformStatusBadge(label: 'Failed', color: semantic.danger),
                  PlatformStatusBadge(label: 'Info', color: semantic.info),
                ],
              ),
            ],
          ),
        ),
        const SizedBox(height: PlatformSpacing.lg),

        // 3. Banners
        ShowcaseSection(
          title: 'PlatformBanner',
          subtitle: 'All 4 semantic tones (info, success, warning, danger).',
          barrelTag: 'components.dart',
          child: Column(
            children: [
              const PlatformBanner(
                title: 'Info banner',
                message: 'Neutral guidance banner for platform announcements.',
              ),
              const SizedBox(height: PlatformSpacing.sm),
              const PlatformBanner(
                title: 'Success banner',
                message: 'All configuration and sandbox checks passed.',
                tone: PlatformBannerTone.success,
              ),
              const SizedBox(height: PlatformSpacing.sm),
              const PlatformBanner(
                title: 'Warning banner',
                message: 'Running with offline sandbox adapters (no backend).',
                tone: PlatformBannerTone.warning,
              ),
              const SizedBox(height: PlatformSpacing.sm),
              PlatformBanner(
                title: 'Danger banner',
                message: 'Example error callout with action slot.',
                tone: PlatformBannerTone.danger,
                action: TextButton(
                  onPressed: () =>
                      PlatformSnackBar.show(context, 'Banner action tapped'),
                  child: const Text('Retry'),
                ),
              ),
            ],
          ),
        ),
        const SizedBox(height: PlatformSpacing.lg),

        // 4. Inputs, Copyable Row & QR Tile
        ShowcaseSection(
          title: 'PlatformTextField, PlatformCopyableCodeRow & PlatformQrTile',
          subtitle:
              'Form controls, screened clipboard copy row, and QR renderer.',
          barrelTag: 'components.dart',
          child: Column(
            crossAxisAlignment: CrossAxisAlignment.start,
            children: [
              PlatformTextField(
                label: 'Workspace Display Name',
                controller: _textController,
                hintText: 'Enter at least 3 characters',
                errorText: _fieldError,
                onChanged: (value) {
                  setState(() {
                    _fieldError = value.trim().length < 3
                        ? 'Minimum 3 characters required'
                        : null;
                  });
                },
              ),
              const SizedBox(height: PlatformSpacing.md),
              PlatformCopyableCodeRow(
                label: 'Reference Code',
                value: 'DDP-2027-SANDBOX-01',
                onCopy: (value) async {
                  await widget.services.clipboardService.copyText(
                    value,
                    kind: ClipboardContentKind.orderReference,
                  );
                },
              ),
              const SizedBox(height: PlatformSpacing.md),
              Center(
                child: Column(
                  children: [
                    const PlatformQrTile(
                      data: 'https://hanmactu712.github.io/ducdang-platform/',
                      size: 160,
                      semanticsLabel: 'ducdang_platform documentation QR code',
                    ),
                    const SizedBox(height: PlatformSpacing.xs),
                    Text(
                      'PlatformQrTile (160dp)',
                      style: theme.textTheme.bodySmall,
                    ),
                  ],
                ),
              ),
            ],
          ),
        ),
        const SizedBox(height: PlatformSpacing.lg),

        // 5. Async state, Empty state & System Fallback
        ShowcaseSection(
          title: 'PlatformAsyncStateView, PlatformEmptyState & PlatformSystemFallbackView',
          subtitle: 'Toggle AsyncStatus to preview every rendered branch.',
          barrelTag: 'components.dart',
          child: Column(
            crossAxisAlignment: CrossAxisAlignment.stretch,
            children: [
              Wrap(
                spacing: PlatformSpacing.sm,
                runSpacing: PlatformSpacing.sm,
                children: [
                  for (final status in AsyncStatus.values)
                    ChoiceChip(
                      label: Text(status.name),
                      selected: _asyncStatus == status,
                      onSelected: (_) => setState(() => _asyncStatus = status),
                    ),
                ],
              ),
              const SizedBox(height: PlatformSpacing.md),
              Container(
                padding: const EdgeInsets.all(PlatformSpacing.md),
                decoration: BoxDecoration(
                  border: Border.all(color: theme.dividerColor),
                  borderRadius: BorderRadius.circular(PlatformRadii.md),
                ),
                constraints: const BoxConstraints(minHeight: 150),
                child: PlatformAsyncStateView<String>(
                  state: AsyncViewState<String>(
                    status: _asyncStatus,
                    data: _asyncStatus == AsyncStatus.success
                        ? 'Loaded 42 records cleanly.'
                        : null,
                    errorMessage: _asyncStatus == AsyncStatus.failure
                        ? 'Simulated transient failure (HTTP 503).'
                        : null,
                  ),
                  onRetry: () =>
                      setState(() => _asyncStatus = AsyncStatus.success),
                  builder: (context, data) => Center(
                    child: Text(data, style: theme.textTheme.bodyLarge),
                  ),
                ),
              ),
              const SizedBox(height: PlatformSpacing.md),
              Wrap(
                spacing: PlatformSpacing.md,
                runSpacing: PlatformSpacing.md,
                children: [
                  SizedBox(
                    width: 320,
                    child: PlatformCard(
                      child: PlatformEmptyState(
                        title: 'No saved filters',
                        subtitle: 'Create a filter preset to reuse it later.',
                        icon: Icons.filter_alt_off_outlined,
                        action: PlatformButton(
                          label: 'Reset',
                          variant: PlatformButtonVariant.secondary,
                          onPressed: () =>
                              PlatformSnackBar.show(context, 'Empty state CTA'),
                        ),
                      ),
                    ),
                  ),
                  SizedBox(
                    width: 320,
                    height: 340,
                    child: ClipRRect(
                      borderRadius: BorderRadius.circular(PlatformRadii.md),
                      child: DecoratedBox(
                        decoration: BoxDecoration(
                          border: Border.all(color: theme.dividerColor),
                          borderRadius: BorderRadius.circular(
                            PlatformRadii.md,
                          ),
                        ),
                        child: PlatformSystemFallbackView(
                          title: 'Maintenance Mode',
                          message: 'Fallback view for 404, offline, or upgrade gates.',
                          icon: Icons.construction_outlined,
                          actionLabel: 'Back Home',
                          onAction: () => context.go('/overview'),
                        ),
                      ),
                    ),
                  ),
                ],
              ),
            ],
          ),
        ),
        const SizedBox(height: PlatformSpacing.lg),

        // 6. Adaptive & Canonical Layouts
        ShowcaseSection(
          title: '5-Tier Adaptive & Canonical Layouts',
          subtitle:
              'ResponsiveLayoutBuilder, CanonicalConstrainedFeed, '
              'CanonicalListDetailLayout, CanonicalSplitAuthLayout, '
              'and CanonicalThreePaneCanvas.',
          barrelTag: 'layouts.dart',
          child: Column(
            crossAxisAlignment: CrossAxisAlignment.stretch,
            children: [
              ResponsiveLayoutBuilder(
                builder: (context, sizeClass, constraints) => ShowcaseKeyValue(
                  label: 'Active Breakpoint',
                  value:
                      '${sizeClass.name} (width=${constraints.maxWidth.round()}dp, '
                      'medium>=${Breakpoints.medium.round()}, '
                      'expanded>=${Breakpoints.expanded.round()}, '
                      'large>=${Breakpoints.large.round()}, '
                      'xl>=${Breakpoints.extraLarge.round()})',
                  monospace: true,
                ),
              ),
              const SizedBox(height: PlatformSpacing.md),
              Wrap(
                spacing: PlatformSpacing.sm,
                runSpacing: PlatformSpacing.sm,
                children: [
                  PlatformButton(
                    label: 'Preview Split Auth',
                    variant: PlatformButtonVariant.secondary,
                    onPressed: () => context.push('/preview/layout/split-auth'),
                  ),
                  PlatformButton(
                    label: 'Preview Three-Pane',
                    variant: PlatformButtonVariant.secondary,
                    onPressed: () => context.push('/preview/layout/three-pane'),
                  ),
                  PlatformButton(
                    label: 'Preview Appearance',
                    variant: PlatformButtonVariant.secondary,
                    onPressed: () => context.push('/preview/appearance'),
                  ),
                ],
              ),
              const SizedBox(height: PlatformSpacing.md),
              SizedBox(
                height: 220,
                child: DecoratedBox(
                  decoration: BoxDecoration(
                    border: Border.all(color: theme.dividerColor),
                    borderRadius: BorderRadius.circular(PlatformRadii.md),
                  ),
                  child: ClipRRect(
                    borderRadius: BorderRadius.circular(PlatformRadii.md),
                    child: CanonicalListDetailLayout(
                      listWidth: 220,
                      listPane: ListView.builder(
                        itemCount: 4,
                        itemBuilder: (context, idx) => ListTile(
                          selected: _selectedListItem == idx,
                          leading: const Icon(Icons.article_outlined),
                          title: Text('Layout Item ${idx + 1}'),
                          onTap: () => setState(() => _selectedListItem = idx),
                        ),
                      ),
                      detailPane: Center(
                        child: Text(
                          'Detail Pane — Item ${_selectedListItem + 1}\n'
                          '(CanonicalListDetailLayout)',
                          textAlign: TextAlign.center,
                        ),
                      ),
                    ),
                  ),
                ),
              ),
            ],
          ),
        ),
        const SizedBox(height: PlatformSpacing.lg),

        // 7. SettingsSection & AppearanceSettingsView
        const ShowcaseSection(
          title: 'SettingsSection & AppearanceSettingsView',
          subtitle: 'Connected live to ThemeCubit and LocaleCubit from the app shell.',
          barrelTag: 'design_system.dart',
          child: Column(
            crossAxisAlignment: CrossAxisAlignment.stretch,
            children: [
              SettingsSection(
                title: 'Inline Appearance Preview',
                subtitle: 'Changes apply immediately across the whole app.',
                children: [
                  SizedBox(height: 260, child: AppearanceSettingsView()),
                ],
              ),
            ],
          ),
        ),
      ],
    );
  }
}

class _ColorSwatch extends StatelessWidget {
  const new(this.label, this.color);

  final String label;
  final Color color;

  @override
  Widget build(BuildContext context) {
    return Container(
      width: 112,
      padding: const EdgeInsets.all(PlatformSpacing.sm),
      decoration: BoxDecoration(
        color: color,
        borderRadius: BorderRadius.circular(PlatformRadii.sm),
      ),
      child: Column(
        crossAxisAlignment: CrossAxisAlignment.start,
        children: [
          Text(
            label,
            style: const TextStyle(
              color: Colors.white,
              fontWeight: FontWeight.w600,
              fontSize: 12,
            ),
          ),
          Text(
            '#${color.toARGB32().toRadixString(16).substring(2).toUpperCase()}',
            style: const TextStyle(
              color: Colors.white70,
              fontFamily: PlatformFonts.mono,
              fontSize: 10,
            ),
          ),
        ],
      ),
    );
  }
}
