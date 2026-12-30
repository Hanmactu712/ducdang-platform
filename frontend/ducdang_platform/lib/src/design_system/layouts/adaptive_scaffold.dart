import 'package:flutter/material.dart';

import 'breakpoints.dart';
import 'responsive_layout_builder.dart';

/// Immutable destination descriptor for [AdaptiveScaffold].
///
@immutable
class AdaptiveDestination {
  /// Creates an [AdaptiveDestination].
  const AdaptiveDestination({
    required this.icon,
    required this.label,
    this.selectedIcon,
    this.badge,
  });

  /// Unselected navigation icon.
  final IconData icon;

  /// Optional selected icon override.
  final IconData? selectedIcon;

  /// Accessible destination label.
  final String label;

  /// Optional trailing/overlay badge widget.
  final Widget? badge;
}

/// Adaptive navigation scaffold supporting compact bottom bar, medium/expanded
/// navigation rail, and large/extraLarge persistent drawer, with optional legal slots.
///
class AdaptiveScaffold extends StatelessWidget {
  /// Creates an [AdaptiveScaffold].
  const AdaptiveScaffold({
    required this.destinations,
    required this.selectedIndex,
    required this.onDestinationSelected,
    required this.body,
    this.title,
    this.actions = const <Widget>[],
    this.drawerLegalFooter,
    this.railLegalAction,
    this.floatingActionButton,
    super.key,
  });

  /// Top-level navigation destinations.
  final List<AdaptiveDestination> destinations;

  /// Index of the active destination.
  final int selectedIndex;

  /// Callback invoked when a user selects a destination.
  final ValueChanged<int> onDestinationSelected;

  /// Primary screen content.
  final Widget body;

  /// Optional app bar title widget.
  final Widget? title;

  /// Optional app bar trailing action widgets.
  final List<Widget> actions;

  /// Optional compact legal footer displayed inside the persistent drawer.
  final Widget? drawerLegalFooter;

  /// Optional compact legal action displayed at the bottom of the navigation rail.
  final Widget? railLegalAction;

  /// Optional floating action button.
  final Widget? floatingActionButton;

  @override
  Widget build(BuildContext context) {
    return ResponsiveLayoutBuilder(
      builder: (context, sizeClass, _) {
        final appBar = title != null || actions.isNotEmpty
            ? AppBar(title: title, actions: actions)
            : null;

        if (sizeClass == WindowSizeClass.compact) {
          return Scaffold(
            appBar: appBar,
            body: SafeArea(child: body),
            floatingActionButton: floatingActionButton,
            bottomNavigationBar: NavigationBar(
              selectedIndex: selectedIndex,
              onDestinationSelected: onDestinationSelected,
              destinations: destinations
                  .map(
                    (d) => NavigationDestination(
                      icon: d.badge != null
                          ? Badge(label: d.badge, child: Icon(d.icon))
                          : Icon(d.icon),
                      selectedIcon: Icon(d.selectedIcon ?? d.icon),
                      label: d.label,
                    ),
                  )
                  .toList(growable: false),
            ),
          );
        }

        if (sizeClass == WindowSizeClass.medium ||
            sizeClass == WindowSizeClass.expanded) {
          return Scaffold(
            appBar: appBar,
            floatingActionButton: floatingActionButton,
            body: SafeArea(
              child: Row(
                children: [
                  NavigationRail(
                    selectedIndex: selectedIndex,
                    onDestinationSelected: onDestinationSelected,
                    labelType: NavigationRailLabelType.all,
                    trailing: railLegalAction != null
                        ? Expanded(
                            child: Align(
                              alignment: Alignment.bottomCenter,
                              child: Padding(
                                padding: const EdgeInsets.only(bottom: 12),
                                child: railLegalAction,
                              ),
                            ),
                          )
                        : null,
                    destinations: destinations
                        .map(
                          (d) => NavigationRailDestination(
                            icon: d.badge != null
                                ? Badge(label: d.badge, child: Icon(d.icon))
                                : Icon(d.icon),
                            selectedIcon: Icon(d.selectedIcon ?? d.icon),
                            label: Text(d.label),
                          ),
                        )
                        .toList(growable: false),
                  ),
                  const VerticalDivider(width: 1),
                  Expanded(child: body),
                ],
              ),
            ),
          );
        }

        return Scaffold(
          floatingActionButton: floatingActionButton,
          body: SafeArea(
            child: Row(
              children: [
                SizedBox(
                  width: 260,
                  child: Column(
                    children: [
                      Expanded(
                        child: NavigationDrawer(
                          selectedIndex: selectedIndex,
                          onDestinationSelected: onDestinationSelected,
                          children: [
                            if (title != null)
                              Padding(
                                padding: const EdgeInsets.all(16),
                                child: title,
                              ),
                            for (final d in destinations)
                              NavigationDrawerDestination(
                                icon: Icon(d.icon),
                                selectedIcon: Icon(d.selectedIcon ?? d.icon),
                                label: Text(d.label),
                              ),
                          ],
                        ),
                      ),
                      if (drawerLegalFooter != null)
                        Padding(
                          padding: const EdgeInsets.all(12),
                          child: drawerLegalFooter,
                        ),
                    ],
                  ),
                ),
                const VerticalDivider(width: 1),
                Expanded(
                  child: Column(
                    children: [
                      if (appBar != null) appBar,
                      Expanded(child: body),
                    ],
                  ),
                ),
              ],
            ),
          ),
        );
      },
    );
  }
}
