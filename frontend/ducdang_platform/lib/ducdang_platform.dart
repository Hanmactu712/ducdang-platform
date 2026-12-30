/// Unified public API barrel for `ducdang_platform`.
///
/// Re-exports all 8 platform capabilities and unified EN/VI localizations.
/// Consumers may also import capability-scoped entrypoints such as
/// `package:ducdang_platform/core.dart` or `package:ducdang_platform/payments.dart`.
library;

export 'auth.dart';
export 'compliance_vn.dart';
export 'core.dart';
export 'design_system.dart';
export 'l10n.dart';
export 'notifications.dart';
export 'observability_firebase.dart';
export 'payments.dart';
export 'security.dart';
