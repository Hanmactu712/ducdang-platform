import 'package:material_ui/material_ui.dart';

import '../../../../components.dart';

/// Non-blocking inline banner shown while verifying an existing session token.
///
class SessionVerificationBanner extends StatelessWidget {
  /// Creates a [SessionVerificationBanner].
  const SessionVerificationBanner({
    this.message = 'Verifying your session…',
    super.key,
  });

  /// Accessible progress label.
  final String message;

  @override
  Widget build(BuildContext context) {
    return PlatformBanner(
      message: message,
      action: const SizedBox(
        width: 16,
        height: 16,
        child: CircularProgressIndicator(strokeWidth: 2),
      ),
    );
  }
}
