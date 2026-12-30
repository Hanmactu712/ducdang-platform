/// Public API barrel for `ducdang_platform/security.dart`.
///
/// Re-exports `PlatformClipboardService` and `MediaExportService` from `ducdang_platform/core.dart`
/// so consumers get the complete `FR-061-19` client security surface from one barrel.
///
library;

export 'core.dart'
    show
        ClipboardContentKind,
        ClipboardCopyRejected,
        ClipboardCopyResult,
        ClipboardCopySuccess,
        ClipboardRejectionReason,
        DefaultMediaExportService,
        DefaultPlatformClipboardService,
        MediaExportService,
        MediaPayload,
        PlatformClipboardService;

export 'src/security/data/security_data.dart';
export 'src/security/domain/security_domain.dart';
export 'src/security/presentation/inactivity_lock_gate.dart';
export 'src/security/presentation/screen_protection_gate.dart';
