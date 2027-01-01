import 'package:material_ui/material_ui.dart';

import '../domain/notification_entities.dart';
import 'mandatory_category_badge.dart';

/// Accessible toggle row for a single `(category, channel)` preference.
///
class NotificationChannelSwitchRow extends StatelessWidget {
  /// Creates a [NotificationChannelSwitchRow].
  const NotificationChannelSwitchRow({
    required this.preference,
    required this.onChanged,
    super.key,
  });

  /// Active preference model.
  final NotificationPreference preference;

  /// Callback emitting desired enabled state (ignored when mandatory).
  final ValueChanged<bool> onChanged;

  @override
  Widget build(BuildContext context) {
    return SwitchListTile(
      value: preference.isEnabled,
      title: Text(preference.channelKey.name.toUpperCase()),
      subtitle: preference.isMandatory
          ? const Align(
              alignment: Alignment.centerLeft,
              child: MandatoryCategoryBadge(),
            )
          : null,
      onChanged: preference.isMandatory ? null : onChanged,
    );
  }
}
