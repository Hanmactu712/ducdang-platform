/// Unified localization barrel for `ducdang_platform`.
///
/// Re-exports generated [DucDangPlatformLocalizations] delegates along with
/// [resolveDucDangPlatformLocalizations] for safe English fallback.
library;

import 'package:flutter/widgets.dart';

import 'l10n/ducdang_platform_localizations.dart';
import 'l10n/ducdang_platform_localizations_en.dart';

export 'l10n/ducdang_platform_localizations.dart';
export 'l10n/ducdang_platform_localizations_en.dart';
export 'l10n/ducdang_platform_localizations_vi.dart';

/// Resolves [DucDangPlatformLocalizations] from [context], safely falling back
/// to [DucDangPlatformLocalizationsEn] when the delegate is omitted or an
/// unsupported locale is active.
DucDangPlatformLocalizations resolveDucDangPlatformLocalizations(
  BuildContext context,
) =>
    Localizations.of<DucDangPlatformLocalizations>(
      context,
      DucDangPlatformLocalizations,
    ) ??
    DucDangPlatformLocalizationsEn();
