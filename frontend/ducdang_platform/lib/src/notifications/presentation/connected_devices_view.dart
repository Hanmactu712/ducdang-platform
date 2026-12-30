import 'package:flutter/material.dart';
import '../../../core.dart';

import '../domain/notification_entities.dart';

/// Connected push devices management view with remove actions and empty/error states.
///
class ConnectedDevicesView extends StatelessWidget {
  /// Creates a [ConnectedDevicesView].
  const ConnectedDevicesView({
    required this.state,
    required this.onRetry,
    required this.onRemoveDevice,
    super.key,
  });

  /// Current connected devices async state.
  final AsyncViewState<List<ConnectedPushDevice>> state;

  /// Retry callback on failure.
  final VoidCallback onRetry;

  /// Remove device callback receiving `deviceId`.
  final ValueChanged<String> onRemoveDevice;

  @override
  Widget build(BuildContext context) {
    return switch (state.status) {
      AsyncStatus.initial || AsyncStatus.loading => const Center(
          child: CircularProgressIndicator(),
        ),
      AsyncStatus.empty => const Center(
          child: Text('No connected push devices.'),
        ),
      AsyncStatus.failure => Center(
          child: Column(
            mainAxisSize: MainAxisSize.min,
            children: [
              Text(state.errorMessage ?? 'Unable to load devices.'),
              const SizedBox(height: 8),
              FilledButton(onPressed: onRetry, child: const Text('Retry')),
            ],
          ),
        ),
      AsyncStatus.success => ListView.builder(
          itemCount: state.data?.length ?? 0,
          itemBuilder: (context, index) {
            final device = state.data![index];
            return ListTile(
              leading: const Icon(Icons.devices_outlined),
              title: Text(device.displayLabel),
              subtitle: Text(device.platform),
              trailing: IconButton(
                tooltip: 'Remove device',
                icon: const Icon(Icons.delete_outline),
                onPressed: () => onRemoveDevice(device.deviceId),
              ),
            );
          },
        ),
    };
  }
}
