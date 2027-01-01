import 'package:material_ui/material_ui.dart';

import '../../../../components.dart';

import '../../domain/entities/auth_entities.dart';

/// Factor selector shown during 2FA challenge when `enrolledFactors.length > 1`.
///
class MfaFactorPicker extends StatelessWidget {
  /// Creates an [MfaFactorPicker].
  const MfaFactorPicker({
    required this.factors,
    required this.selectedFactorUid,
    required this.onSelected,
    super.key,
  });

  /// Enrolled factors available for challenge.
  final List<MfaFactorInfo> factors;

  /// Currently selected factor UID.
  final String? selectedFactorUid;

  /// Selection callback.
  final ValueChanged<MfaFactorInfo> onSelected;

  @override
  Widget build(BuildContext context) {
    return Column(
      crossAxisAlignment: CrossAxisAlignment.stretch,
      children: [
        for (final factor in factors)
          Padding(
            padding: const EdgeInsets.only(bottom: 8),
            child: PlatformCard(
              onTap: () => onSelected(factor),
              child: Row(
                children: [
                  Icon(
                    factor.factorType == MfaFactorType.totp
                        ? Icons.phonelink_lock_outlined
                        : Icons.sms_outlined,
                  ),
                  const SizedBox(width: 12),
                  Expanded(child: Text(factor.displayName)),
                  if (factor.uid == selectedFactorUid)
                    Icon(
                      Icons.check_circle,
                      color: Theme.of(context).colorScheme.primary,
                    ),
                ],
              ),
            ),
          ),
      ],
    );
  }
}
