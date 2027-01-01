import 'package:material_ui/material_ui.dart';

import '../domain/notification_entities.dart';
import 'mandatory_category_badge.dart';
import 'notification_channel_switch_row.dart';

/// Groups channel toggles for a single notification category.
///
class NotificationCategoryTile extends StatelessWidget {
  /// Creates a [NotificationCategoryTile].
  const NotificationCategoryTile({
    required this.categoryTitle,
    required this.preferences,
    required this.onToggle,
    super.key,
  });

  /// Localized category heading.
  final String categoryTitle;

  /// Preferences belonging to this category.
  final List<NotificationPreference> preferences;

  /// Toggle callback receiving `(preference, enabled)`.
  final void Function(NotificationPreference preference, bool enabled) onToggle;

  @override
  Widget build(BuildContext context) {
    final hasMandatory = preferences.any((p) => p.isMandatory);
    return Card(
      margin: const EdgeInsets.only(bottom: 12),
      child: Padding(
        padding: const EdgeInsets.all(12),
        child: Column(
          crossAxisAlignment: CrossAxisAlignment.start,
          children: [
            Row(
              children: [
                Expanded(
                  child: Text(
                    categoryTitle,
                    style: Theme.of(context).textTheme.titleSmall,
                  ),
                ),
                if (hasMandatory) const MandatoryCategoryBadge(),
              ],
            ),
            for (final pref in preferences)
              NotificationChannelSwitchRow(
                preference: pref,
                onChanged: (enabled) => onToggle(pref, enabled),
              ),
          ],
        ),
      ),
    );
  }
}
