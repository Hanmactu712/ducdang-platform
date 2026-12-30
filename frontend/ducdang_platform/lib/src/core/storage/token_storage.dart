/// Minimal token-read abstraction implemented by vault storage implementations.
///
abstract interface class TokenStorage {
  /// Returns the active authentication token, or `null` when signed out.
  Future<String?> getAuthToken();
}
