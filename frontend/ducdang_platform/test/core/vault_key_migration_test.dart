import 'package:ducdang_platform/core.dart';
import 'package:flutter_test/flutter_test.dart';

void main() {
  group('VaultKeyMigrationHelper', () {
    test('migrates legacy versioned keys and deletes legacy entries', () async {
      final vault = InMemorySecureStorageVault();
      await vault.write('v1:app:token', 'tok-123');
      await vault.write('v1:app:theme', 'dark');
      await vault.write('v1:other:keep', 'untouched');

      final helper = VaultKeyMigrationHelper(
        vault: vault,
        policy: const VaultKeyMigrationPolicy(
          namespace: 'app',
          currentVersion: 2,
          legacyPrefixes: ['v1'],
        ),
      );

      final migrated = await helper.migrateIfNeeded();
      expect(migrated, 2);
      expect(await vault.read('v2:app:token'), 'tok-123');
      expect(await vault.read('v2:app:theme'), 'dark');
      expect(await vault.read('v1:app:token'), isNull);
      expect(await vault.read('v1:other:keep'), 'untouched');
    });

    test('wipeNamespaceAndRekey clears only its namespace', () async {
      final vault = InMemorySecureStorageVault();
      await vault.write('v2:app:token', 'tok-a');
      await vault.write('v2:app:refresh', 'ref-a');
      await vault.write('v2:sibling:token', 'tok-b');

      final helper = VaultKeyMigrationHelper(
        vault: vault,
        policy: const VaultKeyMigrationPolicy(
          namespace: 'app',
          currentVersion: 2,
          legacyPrefixes: ['v1'],
        ),
      );

      await helper.wipeNamespaceAndRekey();
      expect(await vault.read('v2:app:token'), isNull);
      expect(await vault.read('v2:app:refresh'), isNull);
      expect(await vault.read('v2:sibling:token'), 'tok-b');
    });
  });
}
