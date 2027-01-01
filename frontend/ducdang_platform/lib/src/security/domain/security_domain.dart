/// Web inactivity enforcement strategy for `InactivityLockGate`.
///
enum WebInactivityPolicy {
  /// Default pass-through on Web (preserves `Persistence.NONE` admin UX).
  passThrough,

  /// Opt-in idle timeout wiping session and forcing re-login after inactivity.
  idleForceRelogin,
}

/// Configurable native method/event channel names for screen protection.
///
/// Defaults to `platform.security/*`; consuming apps pass their own reverse-DNS prefix.
///
class ScreenProtectionConfig {
  /// Creates a [ScreenProtectionConfig].
  const ScreenProtectionConfig({
    this.methodChannelName = defaultMethodChannelName,
    this.eventChannelName = defaultEventChannelName,
  });

  /// Default method channel name for reusable apps.
  static const String defaultMethodChannelName =
      'platform.security/screen_protection';

  /// Default event channel name for reusable apps.
  static const String defaultEventChannelName =
      'platform.security/screen_capture';

  /// Configured method channel name.
  final String methodChannelName;

  /// Configured event channel name.
  final String eventChannelName;
}

/// Abstraction over OS biometric / device-PIN authentication (`local_auth`).
///
abstract interface class LocalAuthAdapter {
  /// Attempts biometric or device-PIN authentication.
  Future<bool> authenticate({required String localizedReason});
}

/// Contract controlling native screenshot/screen-capture hardening.
///
abstract interface class ScreenProtectionService {
  /// Enables or disables screenshot protection (`FLAG_SECURE` / privacy shield).
  Future<void> setProtected({required bool enabled});

  /// Stream emitting `true` while screen capture / recording is detected.
  Stream<bool> get captureStateChanges;
}

/// Pure Dart input validators reusable across auth, checkout, and legal forms.
///
abstract final class PlatformInputValidators {
  static final RegExp _email = RegExp(
    r'^[A-Za-z0-9._%+-]+@[A-Za-z0-9.-]+\.[A-Za-z]{2,}$',
  );
  static final RegExp _vnHotline = RegExp(r'^(?:\+84|0)[1-9]\d{7,9}$');
  static final RegExp _vnMst = RegExp(r'^\d{10}(-\d{3})?$');
  static final RegExp _totp = RegExp(r'^\d{6}$');

  /// Validates an email address.
  static bool isValidEmail(String value) => _email.hasMatch(value.trim());

  /// Validates a Vietnamese phone/hotline number.
  static bool isValidVietnameseHotline(String value) =>
      _vnHotline.hasMatch(value.replaceAll(RegExp(r'[\s\-()]'), ''));

  /// Validates a Vietnamese enterprise tax code (`MST`: `^\d{10}(-\d{3})?$`).
  static bool isValidVietnameseEnterpriseCode(String value) =>
      _vnMst.hasMatch(value.trim());

  /// Validates a 6-digit TOTP authenticator code.
  static bool isValidTotpCode(String value) => _totp.hasMatch(value.trim());

  /// Returns `true` when [value] is non-null and non-empty after trimming.
  static bool isNonEmptyTrimmed(String? value) =>
      value != null && value.trim().isNotEmpty;
}
