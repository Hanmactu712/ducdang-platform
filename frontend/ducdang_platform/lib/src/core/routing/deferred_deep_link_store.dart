/// Stores a sanitized internal route path from an unauthenticated deep link or
/// notification tap until authentication completes.
///
abstract interface class DeferredDeepLinkStore {
  /// Currently stored pending route, if any.
  String? get pendingRoute;

  /// Saves a sanitized relative route path.
  void setPendingRoute(String sanitizedPath);

  /// Returns and clears the stored route (single-shot consumption).
  String? consumePendingRoute();

  /// Clears any stored pending route.
  void clear();
}

/// Default in-memory implementation of [DeferredDeepLinkStore].
///
class InMemoryDeferredDeepLinkStore implements DeferredDeepLinkStore {
  String? _pendingRoute;

  @override
  String? get pendingRoute => _pendingRoute;

  @override
  void setPendingRoute(String sanitizedPath) {
    _pendingRoute = sanitizedPath;
  }

  @override
  String? consumePendingRoute() {
    final value = _pendingRoute;
    _pendingRoute = null;
    return value;
  }

  @override
  void clear() {
    _pendingRoute = null;
  }
}
