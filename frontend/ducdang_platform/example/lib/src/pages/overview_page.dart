import 'package:ducdang_platform/ducdang_platform.dart';
import 'package:flutter_bloc/flutter_bloc.dart';
import 'package:go_router/go_router.dart';
import 'package:material_ui/material_ui.dart';

import '../showcase_services.dart';
import '../widgets/showcase_section.dart';

/// Home overview page summarizing live sandbox state and linking to all 9 barrels.
class OverviewPage extends StatelessWidget {
  /// Creates an [OverviewPage].
  const new({required this.services, super.key});

  /// Shared sandbox services.
  final ShowcaseServices services;

  static const _modules = <_ModuleCardSpec>[
    _ModuleCardSpec(
      route: '/design',
      title: 'Design System',
      barrel: 'design_system.dart',
      summary: 'Tokens, Theme/Locale cubits, 11 Platform* widgets, 5 adaptive layouts.',
      icon: Icons.palette_outlined,
    ),
    _ModuleCardSpec(
      route: '/core',
      title: 'Core Utilities',
      barrel: 'core.dart',
      summary: 'Config, Vault, Logging/PII, Network contracts, Routing, State, Utils.',
      icon: Icons.build_outlined,
    ),
    _ModuleCardSpec(
      route: '/security',
      title: 'Security',
      barrel: 'security.dart',
      summary: 'InactivityLockGate, ScreenProtectionGate, SecureUrlHelper, validators.',
      icon: Icons.lock_outline,
    ),
    _ModuleCardSpec(
      route: '/auth',
      title: 'Auth & 2FA',
      barrel: 'auth.dart',
      summary: '7 views, 7 widgets/dialogs/banners, AuthGuardEvaluator, sandbox MFA.',
      icon: Icons.badge_outlined,
    ),
    _ModuleCardSpec(
      route: '/compliance',
      title: 'Compliance VN',
      barrel: 'compliance_vn.dart',
      summary: '3-state MoIT footer, badge, Legal Hub, 7 Markdown disclosure screens.',
      icon: Icons.gavel_outlined,
    ),
    _ModuleCardSpec(
      route: '/payments',
      title: 'Payments & IAP',
      barrel: 'payments.dart',
      summary:
          'Exact integer Money, checkout flow, QR panel, order history, IAP.',
      icon: Icons.payments_outlined,
    ),
    _ModuleCardSpec(
      route: '/notifications',
      title: 'Notifications',
      barrel: 'notifications.dart',
      summary: 'Bell, inbox panel, preferences, mandatory badges, connected devices.',
      icon: Icons.notifications_outlined,
    ),
    _ModuleCardSpec(
      route: '/observability',
      title: 'Observability',
      barrel: 'observability_firebase.dart',
      summary:
          'Web-safe Crashlytics sink, MonitoringFacade, ring buffer stream.',
      icon: Icons.monitor_heart_outlined,
    ),
    _ModuleCardSpec(
      route: '/design',
      title: 'Localizations (EN / VI)',
      barrel: 'l10n.dart',
      summary:
          'DucDangPlatformLocalizations with safe English fallback helper.',
      icon: Icons.translate_outlined,
    ),
  ];

  @override
  Widget build(BuildContext context) {
    final l10n = resolveDucDangPlatformLocalizations(context);
    final semantic =
        Theme.of(context).extension<PlatformSemanticColors>() ??
        PlatformSemanticColors.light;

    return StartupInteractiveMarker(
      tracker: services.startupTracker,
      label: 'overview_interactive',
      child: CanonicalConstrainedFeed(
        maxWidth: 1040,
        footer: MoitLegalFooter(
          mode: MoitComplianceMode.approved,
          entity: services.sampleEntity,
          onOpenDisclosure: (type) => context.go('/preview/legal/${type.name}'),
        ),
        children: [
          const PlatformBanner(
            title: 'ducdang_platform v1.0.1 — Interactive Showcase',
            message:
                'All 9 public barrels run locally with deterministic sandbox '
                'adapters. Toggle theme or EN/VI locale from the header bar.',
          ),
          const SizedBox(height: PlatformSpacing.lg),
          ShowcaseSection(
            title: 'Live Platform Status',
            subtitle:
                'Real-time state from ThemeCubit, LocaleCubit, AuthCubit, '
                'UnreadCountCubit, and StartupPerformanceTracker.',
            barrelTag: 'ducdang_platform.dart',
            child: BlocBuilder<AuthCubit, AuthState>(
              builder: (context, authState) {
                return BlocBuilder<UnreadCountCubit, UnreadCountState>(
                  builder: (context, unreadState) {
                    return BlocBuilder<LocaleCubit, LocaleState>(
                      builder: (context, localeState) {
                        return BlocBuilder<ThemeCubit, ThemeState>(
                          builder: (context, themeState) {
                            final elapsed = services.startupTracker
                                .elapsedBetween(
                                  'main_start',
                                  'overview_interactive',
                                );
                            return Wrap(
                              spacing: PlatformSpacing.sm,
                              runSpacing: PlatformSpacing.sm,
                              children: [
                                PlatformStatusBadge(
                                  label: 'Theme: ${themeState.themeMode.name}',
                                  color: Theme.of(context).colorScheme.primary,
                                ),
                                PlatformStatusBadge(
                                  label:
                                      'Locale: ${localeState.language.nativeLabel}',
                                  color: semantic.info,
                                ),
                                PlatformStatusBadge(
                                  label: 'Auth: ${authState.status.name}',
                                  color:
                                      authState.status ==
                                          AuthStatus.authenticated
                                      ? semantic.success
                                      : semantic.warning,
                                ),
                                PlatformStatusBadge(
                                  label: 'Unread: ${unreadState.count}',
                                  color: unreadState.isPollingFallback
                                      ? semantic.warning
                                      : semantic.success,
                                ),
                                PlatformStatusBadge(
                                  label:
                                      'Logs: ${services.logSink.snapshot.length}',
                                  color: semantic.info,
                                ),
                                PlatformStatusBadge(
                                  label:
                                      'TTI: ${elapsed?.inMilliseconds ?? 0}ms',
                                  color: semantic.success,
                                ),
                                PlatformStatusBadge(
                                  label:
                                      'Sample l10n: ${l10n.designConfirmAction}',
                                  color: semantic.info,
                                ),
                              ],
                            );
                          },
                        );
                      },
                    );
                  },
                );
              },
            ),
          ),
          const SizedBox(height: PlatformSpacing.lg),
          LayoutBuilder(
            builder: (context, constraints) {
              final columns = constraints.maxWidth >= 900
                  ? 3
                  : constraints.maxWidth >= 560
                  ? 2
                  : 1;
              const spacing = PlatformSpacing.md;
              final itemWidth =
                  (constraints.maxWidth - spacing * (columns - 1)) / columns;

              return Wrap(
                spacing: spacing,
                runSpacing: spacing,
                children: [
                  for (final module in _modules)
                    SizedBox(
                      width: itemWidth,
                      child: PlatformCard(
                        onTap: () => context.go(module.route),
                        child: Column(
                          crossAxisAlignment: CrossAxisAlignment.start,
                          children: [
                            Row(
                              children: [
                                Icon(
                                  module.icon,
                                  color: Theme.of(context).colorScheme.primary,
                                ),
                                const SizedBox(width: PlatformSpacing.sm),
                                Expanded(
                                  child: Text(
                                    module.title,
                                    style: Theme.of(context)
                                        .textTheme
                                        .titleSmall
                                        ?.copyWith(fontWeight: FontWeight.w600),
                                  ),
                                ),
                                const Icon(Icons.chevron_right, size: 18),
                              ],
                            ),
                            const SizedBox(height: PlatformSpacing.sm),
                            PlatformStatusBadge(
                              label: module.barrel,
                              color: Theme.of(context).colorScheme.secondary,
                            ),
                            const SizedBox(height: PlatformSpacing.sm),
                            Text(
                              module.summary,
                              style: Theme.of(context).textTheme.bodySmall,
                            ),
                          ],
                        ),
                      ),
                    ),
                ],
              );
            },
          ),
        ],
      ),
    );
  }
}

class _ModuleCardSpec {
  const new({
    required this.route,
    required this.title,
    required this.barrel,
    required this.summary,
    required this.icon,
  });

  final String route;
  final String title;
  final String barrel;
  final String summary;
  final IconData icon;
}
