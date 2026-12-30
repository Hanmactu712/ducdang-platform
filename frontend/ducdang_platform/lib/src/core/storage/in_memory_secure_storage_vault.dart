import 'secure_storage_vault.dart';

/// Ephemeral in-memory [SecureStorageVault].
///
/// Default vault on Web (and mandatory for Web admin portals paired with
/// Firebase Auth `Persistence.NONE`).
///
class InMemorySecureStorageVault implements SecureStorageVault {
  /// Creates an [InMemorySecureStorageVault].
  InMemorySecureStorageVault({this.authTokenKey = 'auth_token'});

  /// Key used by [getAuthToken].
  final String authTokenKey;

  final Map<String, String> _store = <String, String>{};

  @override
  Future<String?> read(String key) async => _store[key];

  @override
  Future<void> write(String key, String value) async {
    _store[key] = value;
  }

  @override
  Future<void> delete(String key) async {
    _store.remove(key);
  }

  @override
  Future<Set<String>> listKeys() async => Set<String>.unmodifiable(_store.keys);

  @override
  Future<void> deleteAll() async {
    _store.clear();
  }

  @override
  Future<String?> getAuthToken() => read(authTokenKey);
}
