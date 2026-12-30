import 'package:equatable/equatable.dart';

import 'secure_storage_vault.dart';

/// Policy defining versioned key naming and migration rules for a vault namespace.
///
class VaultKeyMigrationPolicy extends Equatable {
  /// Creates a [VaultKeyMigrationPolicy].
  const VaultKeyMigrationPolicy({
    required this.namespace,
    required this.currentVersion,
    this.legacyPrefixes = const <String>[],
  }) : assert(currentVersion >= 1, 'currentVersion must be >= 1');

  /// Non-empty lowercase namespace matching `[a-z0-9_.-]+`.
  final String namespace;

  /// Active key schema version (`>= 1`).
  final int currentVersion;

  /// Prior version prefixes (e.g. `['v1']`) migrated into `v<currentVersion>`.
  final List<String> legacyPrefixes;

  /// Active prefix `v<currentVersion>:<namespace>:`.
  String get currentPrefix => 'v$currentVersion:$namespace:';

  /// Builds the versioned key name for [logicalKey].
  String formatKey(String logicalKey) => '$currentPrefix$logicalKey';

  @override
  List<Object?> get props => [namespace, currentVersion, legacyPrefixes];
}

/// Migrates versioned vault keys and wipes a single namespace atomically on logout.
///
class VaultKeyMigrationHelper {
  /// Creates a [VaultKeyMigrationHelper].
  const VaultKeyMigrationHelper({
    required this.vault,
    required this.policy,
  });

  /// Target vault instance.
  final SecureStorageVault vault;

  /// Namespace and version policy.
  final VaultKeyMigrationPolicy policy;

  /// Moves keys from [VaultKeyMigrationPolicy.legacyPrefixes] into
  /// `v<currentVersion>:<namespace>:<key>` and deletes legacy entries.
  ///
  /// Returns the number of migrated keys.
  Future<int> migrateIfNeeded() async {
    final keys = await vault.listKeys();
    var migrated = 0;

    for (final legacy in policy.legacyPrefixes) {
      final prefix = '$legacy:${policy.namespace}:';
      for (final key in keys) {
        if (!key.startsWith(prefix)) continue;
        final logicalKey = key.substring(prefix.length);
        final targetKey = policy.formatKey(logicalKey);
        final value = await vault.read(key);
        if (value != null && await vault.read(targetKey) == null) {
          await vault.write(targetKey, value);
          migrated++;
        }
        await vault.delete(key);
      }
    }

    return migrated;
  }

  /// Atomically wipes all keys belonging to [policy]'s namespace across active
  /// and legacy versions without affecting sibling namespaces.
  Future<void> wipeNamespaceAndRekey() async {
    final keys = await vault.listKeys();
    final prefixes = <String>{
      policy.currentPrefix,
      for (final legacy in policy.legacyPrefixes)
        '$legacy:${policy.namespace}:',
    };

    for (final key in keys) {
      if (prefixes.any(key.startsWith)) {
        await vault.delete(key);
      }
    }
  }
}
