import 'package:flutter/services.dart';

/// Allowed clipboard payload categories.
///
/// Sensitive credential/PII categories are intentionally excluded at compile time.
///
enum ClipboardContentKind {
  /// Referral invitation code.
  referralCode,

  /// Public share link URL.
  shareableUrl,

  /// Order tracking reference identifier.
  orderReference,

  /// Payment transfer memo or deposit address.
  paymentReference,

  /// Catalog identifier.
  modelIdentifier,

  /// Code snippet content.
  codeSnippet,

  /// Explicitly user-requested exported text.
  exportedText,
}

/// Structured reason explaining why a clipboard copy request was blocked.
enum ClipboardRejectionReason {
  /// Input was empty or whitespace-only.
  emptyValue,

  /// Payload matched a JWT, Bearer header, or API secret pattern.
  sensitiveTokenOrCredential,

  /// Payload contained unmasked email, phone, or disallowed account PII.
  unmaskedPii,
}

/// Outcome returned by [PlatformClipboardService.copyText].
sealed class ClipboardCopyResult {
  const ClipboardCopyResult();
}

/// Clipboard write succeeded after passing screening.
final class ClipboardCopySuccess extends ClipboardCopyResult {
  /// Creates a [ClipboardCopySuccess].
  const ClipboardCopySuccess();
}

/// Clipboard write was blocked before touching the OS clipboard.
final class ClipboardCopyRejected extends ClipboardCopyResult {
  /// Creates a [ClipboardCopyRejected].
  const ClipboardCopyRejected(this.reason);

  /// Rejection classification.
  final ClipboardRejectionReason reason;
}

/// Security-screened clipboard service rejecting credentials and unmasked PII.
///
abstract interface class PlatformClipboardService {
  /// Screens [value] before writing to the system clipboard.
  Future<ClipboardCopyResult> copyText(
    String value, {
    required ClipboardContentKind kind,
    Iterable<String> disallowedValues = const <String>[],
  });
}

/// Default implementation of [PlatformClipboardService].
///
class DefaultPlatformClipboardService implements PlatformClipboardService {
  /// Creates a [DefaultPlatformClipboardService].
  DefaultPlatformClipboardService({
    Iterable<String> Function()? disallowedValuesProvider,
    Future<void> Function(String text)? writePlainText,
  })  : _disallowedValuesProvider = disallowedValuesProvider,
        _writePlainText = writePlainText ?? _defaultWritePlainText;

  final Iterable<String> Function()? _disallowedValuesProvider;
  final Future<void> Function(String text) _writePlainText;

  static final RegExp _jwtPattern = RegExp(
    r'eyJ[A-Za-z0-9_-]{8,}\.eyJ[A-Za-z0-9_-]{8,}\.[A-Za-z0-9_-]{4,}',
  );
  static final RegExp _bearerPattern = RegExp(
    r'\bBearer\s+[A-Za-z0-9._~+/=-]{8,}',
    caseSensitive: false,
  );
  static final RegExp _apiKeyPattern = RegExp(
    r'\b(?:sk-(?:proj-|live-|test-)?[A-Za-z0-9_-]{12,}|ghp_[A-Za-z0-9]{20,}|github_pat_[A-Za-z0-9_]{20,})\b',
  );
  static final RegExp _emailPattern = RegExp(
    r'\b[A-Za-z0-9._%+-]+@[A-Za-z0-9.-]+\.[A-Za-z]{2,}\b',
  );
  static final RegExp _phonePattern = RegExp(
    r'(?:\+|00)?[1-9][0-9\s\-()]{7,16}[0-9]',
  );

  static const Set<ClipboardContentKind> _proseKinds = <ClipboardContentKind>{
    ClipboardContentKind.shareableUrl,
    ClipboardContentKind.codeSnippet,
    ClipboardContentKind.exportedText,
  };

  @override
  Future<ClipboardCopyResult> copyText(
    String value, {
    required ClipboardContentKind kind,
    Iterable<String> disallowedValues = const <String>[],
  }) async {
    if (value.trim().isEmpty) {
      return const ClipboardCopyRejected(ClipboardRejectionReason.emptyValue);
    }

    if (_jwtPattern.hasMatch(value) ||
        _bearerPattern.hasMatch(value) ||
        _apiKeyPattern.hasMatch(value)) {
      return const ClipboardCopyRejected(
        ClipboardRejectionReason.sensitiveTokenOrCredential,
      );
    }

    final lowerValue = value.toLowerCase();
    final combined = <String>[
      ...?_disallowedValuesProvider?.call(),
      ...disallowedValues,
    ];
    for (final rawDisallowed in combined) {
      final candidate = rawDisallowed.trim().toLowerCase();
      if (candidate.length >= 4 && lowerValue.contains(candidate)) {
        return const ClipboardCopyRejected(
          ClipboardRejectionReason.unmaskedPii,
        );
      }
    }

    if (!_proseKinds.contains(kind)) {
      if (_emailPattern.hasMatch(value) || _phonePattern.hasMatch(value)) {
        return const ClipboardCopyRejected(
          ClipboardRejectionReason.unmaskedPii,
        );
      }
    }

    await _writePlainText(value);
    return const ClipboardCopySuccess();
  }

  static Future<void> _defaultWritePlainText(String text) {
    return Clipboard.setData(ClipboardData(text: text));
  }
}
