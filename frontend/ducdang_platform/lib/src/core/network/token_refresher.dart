/// Contract for obtaining fresh authentication tokens and clearing cached state.
///
abstract interface class TokenRefresher {
  /// Returns a valid bearer token, refreshing when [forceRefresh] is `true` or expired.
  Future<String?> getFreshToken({bool forceRefresh = false});

  /// Clears any cached token state on sign-out or revocation.
  Future<void> clearTokenCache();
}
