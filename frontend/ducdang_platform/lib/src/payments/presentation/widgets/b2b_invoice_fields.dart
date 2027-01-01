import 'package:material_ui/material_ui.dart';

import '../../../../components.dart';

import '../../domain/entities/payment_entities.dart';

/// Optional generic B2B invoice capture form validating Vietnamese `MST` format
/// (`^\d{10}(-\d{3})?$`).
///
class B2bInvoiceFields extends StatefulWidget {
  /// Creates a [B2bInvoiceFields] form section.
  const B2bInvoiceFields({
    required this.onChanged,
    this.initialValue,
    super.key,
  });

  /// Optional initial B2B invoice values.
  final B2bInvoiceInfo? initialValue;

  /// Invoked whenever any invoice field changes (`null` when all are empty).
  final ValueChanged<B2bInvoiceInfo?> onChanged;

  @override
  State<B2bInvoiceFields> createState() => _B2bInvoiceFieldsState();
}

class _B2bInvoiceFieldsState extends State<B2bInvoiceFields> {
  late final TextEditingController _taxCode;
  late final TextEditingController _legalName;
  late final TextEditingController _address;

  @override
  void initState() {
    super.initState();
    _taxCode = TextEditingController(text: widget.initialValue?.taxCode ?? '');
    _legalName = TextEditingController(
      text: widget.initialValue?.legalName ?? '',
    );
    _address = TextEditingController(
      text: widget.initialValue?.registeredAddress ?? '',
    );
  }

  @override
  void dispose() {
    _taxCode.dispose();
    _legalName.dispose();
    _address.dispose();
    super.dispose();
  }

  void _emit() {
    final mst = _taxCode.text.trim();
    final name = _legalName.text.trim();
    final addr = _address.text.trim();
    if (mst.isEmpty && name.isEmpty && addr.isEmpty) {
      widget.onChanged(null);
      return;
    }
    widget.onChanged(
      B2bInvoiceInfo(
        taxCode: mst,
        legalName: name,
        registeredAddress: addr,
      ),
    );
  }

  @override
  Widget build(BuildContext context) {
    return Column(
      crossAxisAlignment: CrossAxisAlignment.stretch,
      children: [
        PlatformTextField(
          label: 'Tax code (MST)',
          controller: _taxCode,
          onChanged: (_) => _emit(),
        ),
        const SizedBox(height: 8),
        PlatformTextField(
          label: 'Company legal name',
          controller: _legalName,
          onChanged: (_) => _emit(),
        ),
        const SizedBox(height: 8),
        PlatformTextField(
          label: 'Registered address',
          controller: _address,
          onChanged: (_) => _emit(),
        ),
      ],
    );
  }
}
