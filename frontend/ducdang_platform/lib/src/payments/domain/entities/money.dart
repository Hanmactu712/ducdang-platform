import 'package:equatable/equatable.dart';
import 'package:meta/meta.dart';

/// Exact integer monetary value object storing [minorUnits] and currency [scale].
///
/// Zero floating-point (`double`) arithmetic is ever performed (`Constitution B8`).
///
@immutable
class Money extends Equatable {
  /// Creates a [Money] value object from exact [minorUnits].
  const Money({
    required this.minorUnits,
    required this.currencyCode,
    required this.scale,
  }) : assert(scale >= 0, 'scale must be >= 0');

  /// Parses a decimal string strictly via integer arithmetic (zero `double` math).
  ///
  /// Rejects empty/whitespace strings, scientific notation (`1e5`), multiple dots,
  /// non-digits, and excess non-zero fractional precision beyond `scale`.
  factory Money.parseDecimalString(
    String raw, {
    required String currencyCode,
    int? scaleOverride,
  }) {
    final code = currencyCode.trim().toUpperCase();
    final scale = scaleOverride ?? defaultCurrencyScales[code] ?? 2;
    if (raw.isEmpty || raw.trim() != raw) {
      throw FormatException(
        'Invalid monetary string (empty or whitespace): "$raw"',
      );
    }
    if (!_decimalPattern.hasMatch(raw)) {
      throw FormatException('Invalid decimal monetary format: "$raw"');
    }

    final isNegative = raw.startsWith('-');
    final unsigned = isNegative ? raw.substring(1) : raw;
    final parts = unsigned.split('.');
    final intPart = parts[0];
    final fracPart = parts.length == 2 ? parts[1] : '';

    if (fracPart.length > scale) {
      final trailing = fracPart.substring(scale);
      if (trailing.replaceAll('0', '').isNotEmpty) {
        throw FormatException(
          'Monetary value "$raw" exceeds scale $scale for $code.',
        );
      }
    }

    final paddedFrac = fracPart.length >= scale
        ? fracPart.substring(0, scale)
        : fracPart.padRight(scale, '0');
    final combined = '$intPart$paddedFrac';
    final parsed = int.tryParse(combined);
    if (parsed == null) {
      throw FormatException('Monetary value "$raw" overflows int64.');
    }

    return Money(
      minorUnits: isNegative ? -parsed : parsed,
      currencyCode: code,
      scale: scale,
    );
  }

  /// Creates a zero-valued [Money] instance for [currencyCode].
  factory Money.zero({required String currencyCode, int? scaleOverride}) {
    final code = currencyCode.trim().toUpperCase();
    final scale = scaleOverride ?? defaultCurrencyScales[code] ?? 2;
    return Money(minorUnits: 0, currencyCode: code, scale: scale);
  }

  /// ISO-4217 fiat scales plus supported crypto settlement scale (`USDT: 2`).
  static const Map<String, int> defaultCurrencyScales = <String, int>{
    'VND': 0,
    'USD': 2,
    'USDT': 2,
  };

  static final RegExp _decimalPattern = RegExp(r'^-?\d+(?:\.\d+)?$');

  /// Exact integer amount in smallest unit of [currencyCode].
  final int minorUnits;

  /// Uppercase ISO-4217 / supported settlement currency code.
  final String currencyCode;

  /// Number of decimal fraction digits represented by [minorUnits].
  final int scale;

  void _assertCompatible(Money other) {
    if (currencyCode != other.currencyCode || scale != other.scale) {
      throw ArgumentError(
        'Cannot combine Money($currencyCode, scale=$scale) with '
        'Money(${other.currencyCode}, scale=${other.scale}).',
      );
    }
  }

  /// Exact integer addition. Throws [ArgumentError] on currency/scale mismatch.
  Money operator +(Money other) {
    _assertCompatible(other);
    return Money(
      minorUnits: minorUnits + other.minorUnits,
      currencyCode: currencyCode,
      scale: scale,
    );
  }

  /// Exact integer subtraction. Throws [ArgumentError] on currency/scale mismatch.
  Money operator -(Money other) {
    _assertCompatible(other);
    return Money(
      minorUnits: minorUnits - other.minorUnits,
      currencyCode: currencyCode,
      scale: scale,
    );
  }

  /// Formats this exact integer amount as a canonical decimal string.
  String toDecimalString() {
    final negative = minorUnits < 0;
    final absVal = negative ? -minorUnits : minorUnits;
    if (scale == 0) {
      return negative ? '-$absVal' : '$absVal';
    }
    final digits = absVal.toString().padLeft(scale + 1, '0');
    final split = digits.length - scale;
    final formatted =
        '${digits.substring(0, split)}.${digits.substring(split)}';
    return negative ? '-$formatted' : formatted;
  }

  @override
  List<Object?> get props => [minorUnits, currencyCode, scale];
}
