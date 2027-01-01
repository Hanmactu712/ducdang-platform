import 'package:material_ui/material_ui.dart';
import 'package:url_launcher/url_launcher.dart';

import '../../../../components.dart';
import '../../domain/entities/iap_entities.dart';

/// Displays mobile IAP products with store-authoritative localized pricing,
/// recurring subscription auto-renewal disclosure, OS subscription management
/// deep link, and Restore Purchases button.
///
class IapStoreView extends StatelessWidget {
  /// Creates an [IapStoreView].
  const IapStoreView({
    required this.products,
    required this.onBuy,
    required this.onRestore,
    super.key,
  });

  /// Loaded store-authoritative products.
  final List<IapStoreProduct> products;

  /// Callback invoked when the user taps Buy.
  final ValueChanged<IapStoreProduct> onBuy;

  /// Callback invoked when the user taps Restore Purchases.
  final VoidCallback onRestore;

  @override
  Widget build(BuildContext context) {
    return ListView(
      padding: const EdgeInsets.all(16),
      children: [
        for (final product in products) ...[
          PlatformCard(
            child: Column(
              crossAxisAlignment: CrossAxisAlignment.stretch,
              children: [
                Text(
                  product.title,
                  style: Theme.of(context).textTheme.titleMedium,
                ),
                const SizedBox(height: 4),
                Text(product.description),
                const SizedBox(height: 8),
                Text(
                  product.localizedPriceDisplay,
                  style: Theme.of(context).textTheme.titleLarge,
                ),
                if (product.productType == IapProductType.subscription &&
                    product.autoRenewalDisclosure != null) ...[
                  const SizedBox(height: 8),
                  Text(
                    product.autoRenewalDisclosure!,
                    style: Theme.of(context).textTheme.bodySmall,
                  ),
                ],
                if (product.managementUrl != null)
                  Align(
                    alignment: Alignment.centerLeft,
                    child: TextButton(
                      onPressed: () => launchUrl(
                        product.managementUrl!,
                        mode: LaunchMode.externalApplication,
                      ),
                      child: const Text('Manage subscription'),
                    ),
                  ),
                const SizedBox(height: 8),
                PlatformButton(
                  label: 'Purchase ${product.localizedPriceDisplay}',
                  onPressed: () => onBuy(product),
                ),
              ],
            ),
          ),
          const SizedBox(height: 12),
        ],
        PlatformButton(
          label: 'Restore Purchases',
          variant: PlatformButtonVariant.secondary,
          onPressed: onRestore,
        ),
      ],
    );
  }
}
