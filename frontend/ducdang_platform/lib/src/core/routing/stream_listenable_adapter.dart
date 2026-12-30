import 'dart:async';

import 'package:flutter/foundation.dart';

/// Adapts a [Stream] into a disposable [ChangeNotifier] for `GoRouter.refreshListenable`.
///
class StreamListenableAdapter extends ChangeNotifier {
  /// Creates a [StreamListenableAdapter] subscribing to [stream].
  StreamListenableAdapter(Stream<Object?> stream) {
    _subscription = stream.listen(
      (_) => notifyListeners(),
      onError: (_) => notifyListeners(),
    );
  }

  late final StreamSubscription<Object?> _subscription;

  @override
  void dispose() {
    unawaited(_subscription.cancel());
    super.dispose();
  }
}
