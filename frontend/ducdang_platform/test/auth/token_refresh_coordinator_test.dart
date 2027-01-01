import 'dart:async';

import 'package:ducdang_platform/auth.dart';
import 'package:ducdang_platform/core.dart';
import 'package:flutter_test/flutter_test.dart';

void main() {
  group('TokenRefreshCoordinator', () {
    test(
      'deduplicates 5 concurrent force-refresh calls to exactly 1 fetch',
      () async {
        var fetchCount = 0;
        final now = DateTime.utc(2026, 12, 27, 12);
        final coordinator = TokenRefreshCoordinator(
          clock: () => now,
          fetcher: ({required bool forceRefresh}) async {
            fetchCount++;
            await Future<void>.delayed(const Duration(milliseconds: 20));
            return TokenMetadata(
              token: 'tok-$fetchCount',
              expirationTime: now.add(const Duration(hours: 1)),
            );
          },
        );

        final results = await Future.wait([
          for (var i = 0; i < 5; i++)
            coordinator.getFreshToken(forceRefresh: true),
        ]);

        expect(fetchCount, 1);
        expect(results, everyElement('tok-1'));
        coordinator.dispose();
      },
    );

    test('external cross-tab sign-out cancels in-flight session and never resurrects stale token', () async {
      var revoked = false;
      final vault = InMemorySecureStorageVault();
      await vault.write('auth_token', 'old-tok');
      final completer = Completer<TokenMetadata?>();
      final now = DateTime.utc(2026, 12, 27, 12);
      final lifecycle = SessionLifecycleNotifier();

      final coordinator = TokenRefreshCoordinator(
        clock: () => now,
        vault: vault,
        lifecycleNotifier: lifecycle,
        onExternalSignOutOrRevocation: () async {
          revoked = true;
        },
        fetcher: ({required bool forceRefresh}) => completer.future,
      );

      final refreshFuture = coordinator.getFreshToken(forceRefresh: true);
      await coordinator.handleExternalSignOutOrRevocation();
      completer.complete(
        TokenMetadata(
          token: 'stale-tok',
          expirationTime: now.add(const Duration(hours: 1)),
        ),
      );

      final token = await refreshFuture;
      expect(revoked, isTrue);
      expect(token, isNull);
      expect(await vault.getAuthToken(), isNull);
      coordinator.dispose();
      await lifecycle.dispose();
    });
  });
}
