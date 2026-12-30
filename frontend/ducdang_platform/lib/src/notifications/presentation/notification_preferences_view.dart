import 'package:flutter/material.dart';
import '../../../core.dart';

import '../domain/notification_entities.dart';
import 'notification_category_tile.dart';

/// Preferences view grouping notification categories and locking mandatory
/// categories ON.
///
class NotificationPreferencesView extends StatelessWidget {
  /// Creates a [NotificationPreferencesView].
  const NotificationPreferencesView({
    required this.state,
    required this.onRetry,
    required this.onToggle,
    super.key,
  });

  /// Current preferences async state.
  final AsyncViewState<List<NotificationPreference>> state;

  /// Retry callback on error.
  final VoidCallback onRetry;

  /// Toggle callback `(preference, enabled)`.
  final void Function(NotificationPreference preference, bool enabled) onToggle;

  @override
  Widget build(BuildContext context) {
    return switch (state.status) {
      AsyncStatus.initial || AsyncStatus.loading => const Center(
          child: CircularProgressIndicator(),
        ),
      AsyncStatus.empty => const Center(
          child: Text('No notification preferences configured.'),
        ),
      AsyncStatus.failure => Center(
          child: Column(
            mainAxisSize: MainAxisSize.min,
            children: [
              Text(state.errorMessage ?? 'Unable to load preferences.'),
              const SizedBox(height: 8),
              FilledButton(onPressed: onRetry, child: const Text('Retry')),
            ],
          ),
        ),
      AsyncStatus.success => Builder(
          builder: (context) {
            final grouped = <String, List<NotificationPreference>>{};
            for (final pref in state.data ?? const <NotificationPreference>[]) {
              grouped.putIfAbsent(pref.categoryKey, () => []).add(pref);
            }
            return ListView(
              padding: const EdgeInsets.all(16),
              children: [
                for (final entry in grouped.entries)
                  NotificationCategoryTile(
                    categoryTitle: entry.key,
                    preferences: entry.value,
                    onToggle: onToggle,
                  ),
              ],
            );
          },
        ),
    };
  }
}
