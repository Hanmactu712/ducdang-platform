import 'package:flutter_secure_storage/flutter_secure_storage.dart';

import 'token_storage.dart';

/// Abstract contract for secure key-value and token vault storage.
///
abstract interface class SecureStorageVault implements TokenStorage {
  /// Reads a value from secure storage by [key].
  Future<String?> read(String key);

  /// Writes a [value] to secure storage under [key].
  Future<void> write(String key, String value);

  /// Deletes an entry by [key] from secure storage.
  Future<void> delete(String key);

  /// Lists all keys currently stored in this vault.
  Future<Set<String>> listKeys();

  /// Deletes all entries from secure storage.
  Future<void> deleteAll();

  @override
  Future<String?> getAuthToken();
}

/// Mobile-safe [SecureStorageVault] backed by OS Keychain/Keystore via
/// [FlutterSecureStorage].
///
class PlatformSecureStorageVault implements SecureStorageVault {
  /// Creates a [PlatformSecureStorageVault].
  const PlatformSecureStorageVault({
    FlutterSecureStorage? storage,
    this.authTokenKey = 'auth_token',
  }) : _storage =
           storage ??
           const FlutterSecureStorage(
             iOptions: IOSOptions(
               accessibility: KeychainAccessibility.first_unlock,
             ),
           );

  final FlutterSecureStorage _storage;

  /// Key used by [getAuthToken].
  final String authTokenKey;

  @override
  Future<String?> read(String key) => _storage.read(key: key);

  @override
  Future<void> write(String key, String value) =>
      _storage.write(key: key, value: value);

  @override
  Future<void> delete(String key) => _storage.delete(key: key);

  @override
  Future<Set<String>> listKeys() async {
    final all = await _storage.readAll();
    return all.keys.toSet();
  }

  @override
  Future<void> deleteAll() => _storage.deleteAll();

  @override
  Future<String?> getAuthToken() => read(authTokenKey);
}
