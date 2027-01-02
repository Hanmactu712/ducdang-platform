import 'package:ducdang_platform/ducdang_platform.dart';
import 'package:flutter_bloc/flutter_bloc.dart';
import 'package:go_router/go_router.dart';
import 'package:material_ui/material_ui.dart';

import '../showcase_services.dart';

/// Persistent 5-destination [AdaptiveScaffold] shell wrapping all showcase pages.
class ShowcaseShell extends StatelessWidget {
  /// Creates a [ShowcaseShell].
  const new({
    required this.services,
    required this.currentPath,
    required this.child,
    super.key,
  });

  /// Shared sandbox services.
  final ShowcaseServices services;

  /// Active route location used to highlight the selected nav destination.
  final String currentPath;

  /// Active page body.
  final Widget child;

  static int _indexForPath(String path) {
    if (path.startsWith('/design')) return 1;
    if (path.startsWith('/core') ||
        path.startsWith('/security') ||
        path.startsWith('/observability')) {
      return 2;
    }
    if (path.startsWith('/auth') || path.startsWith('/compliance')) return 3;
    if (path.startsWith('/payments') || path.startsWith('/notifications')) {
      return 4;
    }
    return 0;
  }

  static void _navigateForIndex(BuildContext context, int index) {
    switch (index) {
      case 0:
        context.go('/overview');
      case 1:
        context.go('/design');
      case 2:
        context.go('/core');
      case 3:
        context.go('/auth');
      case 4:
        context.go('/payments');
    }
  }

  @override
  Widget build(BuildContext context) {
    final selectedIndex = _indexForPath(currentPath);

    return BlocBuilder<UnreadCountCubit, UnreadCountState>(
      builder: (context, unreadState) {
        return BlocBuilder<ThemeCubit, ThemeState>(
          builder: (context, themeState) {
            return BlocBuilder<LocaleCubit, LocaleState>(
              builder: (context, localeState) {
                final destinations = <AdaptiveDestination>[
                  const AdaptiveDestination(
                    icon: Icons.dashboard_outlined,
                    selectedIcon: Icons.dashboard,
                    label: 'Home',
                  ),
                  const AdaptiveDestination(
                    icon: Icons.palette_outlined,
                    selectedIcon: Icons.palette,
                    label: 'Design',
                  ),
                  const AdaptiveDestination(
                    icon: Icons.memory_outlined,
                    selectedIcon: Icons.memory,
                    label: 'Core',
                  ),
                  const AdaptiveDestination(
                    icon: Icons.verified_user_outlined,
                    selectedIcon: Icons.verified_user,
                    label: 'Auth',
                  ),
                  AdaptiveDestination(
                    icon: Icons.shopping_bag_outlined,
                    selectedIcon: Icons.shopping_bag,
                    label: 'Commerce',
                    badge: unreadState.count > 0
                        ? Text('${unreadState.count}')
                        : null,
                  ),
                ];

                final subNav = _subNavForIndex(context, selectedIndex);

                return AdaptiveScaffold(
                  title: Text(
                    'ducdang_platform',
                    style: Theme.of(context).textTheme.titleMedium?.copyWith(
                      fontWeight: FontWeight.w700,
                    ),
                  ),
                  destinations: destinations,
                  selectedIndex: selectedIndex,
                  onDestinationSelected: (idx) =>
                      _navigateForIndex(context, idx),
                  actions: [
                    NotificationBell(
                      unreadCount: unreadState.count,
                      onPressed: () => context.go('/notifications'),
                    ),
                    IconButton(
                      tooltip: 'Switch language (EN / VI)',
                      onPressed: () {
                        final next =
                            localeState.language == SupportedLanguage.english
                            ? SupportedLanguage.vietnamese
                            : SupportedLanguage.english;
                        services.localeCubit.setLanguage(next);
                      },
                      icon: Text(
                        localeState.language.languageCode.toUpperCase(),
                        style: const TextStyle(fontWeight: FontWeight.w700),
                      ),
                    ),
                    IconButton(
                      tooltip: themeState.themeMode == ThemeMode.dark
                          ? 'Switch to light mode'
                          : 'Switch to dark mode',
                      onPressed: () {
                        final next = themeState.themeMode == ThemeMode.dark
                            ? ThemeMode.light
                            : ThemeMode.dark;
                        services.themeCubit.setThemeMode(next);
                      },
                      icon: Icon(
                        themeState.themeMode == ThemeMode.dark
                            ? Icons.light_mode_outlined
                            : Icons.dark_mode_outlined,
                      ),
                    ),
                  ],
                  railLegalAction: MoitCompactLegalEntry(
                    label: 'Legal',
                    onTap: () => context.go('/compliance'),
                  ),
                  drawerLegalFooter: MoitCompactLegalEntry(
                    label: 'Legal & Compliance (MoIT)',
                    onTap: () => context.go('/compliance'),
                  ),
                  body: Column(
                    children: [
                      ?subNav,
                      Expanded(child: child),
                    ],
                  ),
                );
              },
            );
          },
        );
      },
    );
  }

  Widget? _subNavForIndex(BuildContext context, int index) {
    final items = switch (index) {
      2 => const <(String, String, IconData)>[
        ('/core', 'Core Utils', Icons.build_outlined),
        ('/security', 'Security', Icons.lock_outline),
        ('/observability', 'Observability', Icons.monitor_heart_outlined),
      ],
      3 => const <(String, String, IconData)>[
        ('/auth', 'Auth & 2FA', Icons.badge_outlined),
        ('/compliance', 'Compliance VN', Icons.gavel_outlined),
      ],
      4 => const <(String, String, IconData)>[
        ('/payments', 'Payments & IAP', Icons.payments_outlined),
        ('/notifications', 'Notifications', Icons.notifications_outlined),
      ],
      _ => null,
    };

    if (items == null) return null;

    return Container(
      width: double.infinity,
      padding: const EdgeInsets.symmetric(
        horizontal: PlatformSpacing.lg,
        vertical: PlatformSpacing.sm,
      ),
      decoration: BoxDecoration(
        border: Border(
          bottom: BorderSide(color: Theme.of(context).dividerColor),
        ),
      ),
      child: SingleChildScrollView(
        scrollDirection: Axis.horizontal,
        child: Row(
          children: [
            for (final item in items) ...[
              ChoiceChip(
                avatar: Icon(item.$3, size: 16),
                label: Text(item.$2),
                selected: currentPath.startsWith(item.$1),
                onSelected: (_) => context.go(item.$1),
              ),
              const SizedBox(width: PlatformSpacing.sm),
            ],
          ],
        ),
      ),
    );
  }
}
