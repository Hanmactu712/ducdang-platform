import 'package:material_ui/material_ui.dart';

import '../../domain/entities/money.dart';

/// Displays an exact integer [Money] amount formatted with its currency code
/// (zero floating-point conversion).
///
class MoneyText extends StatelessWidget {
  /// Creates a [MoneyText].
  const MoneyText({
    required this.money,
    this.style,
    this.showCurrencyCode = true,
    super.key,
  });

  /// Exact integer money value.
  final Money money;

  /// Optional text style override.
  final TextStyle? style;

  /// Whether to append the currency code (e.g. `VND`, `USD`, `USDT`).
  final bool showCurrencyCode;

  @override
  Widget build(BuildContext context) {
    final formatted = showCurrencyCode
        ? '${money.toDecimalString()} ${money.currencyCode}'
        : money.toDecimalString();
    return Text(formatted, style: style);
  }
}
