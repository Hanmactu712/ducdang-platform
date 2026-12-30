// Conditional export isolating native StoreKit / Google Play billing under `!kIsWeb`.
export 'store_kit_play_iap_adapter_stub.dart'
    if (dart.library.io) 'store_kit_play_iap_adapter_io.dart';
