import 'package:ducdang_platform/core.dart';
import 'package:flutter/material.dart';
import 'package:flutter_test/flutter_test.dart';

void main() {
  group('PlatformRouterFactory & DeferredDeepLinkStore', () {
    test(
        'preserves isPublicLegalRoute & isFocusedWorkspaceRoute flags and disposes cleanly',
        () {
      final def = PlatformRouteDefinition(
        path: '/legal/terms',
        name: 'legal_terms',
        isPublicLegalRoute: true,
        pageBuilder: (_, __) => const Text('Terms'),
      );
      expect(def.isPublicLegalRoute, isTrue);
      expect(def.isFocusedWorkspaceRoute, isFalse);

      final managed = PlatformRouterFactory.create(
        notFoundBuilder: (_, __) => const Text('404'),
        extraRoutes: [
          def.toGoRoute(notFoundBuilder: (_, __) => const Text('404')),
        ],
        initialLocation: '/legal/terms',
      );
      expect(managed.router, isNotNull);
      managed.dispose();
    });

    test('DeferredDeepLinkStore has single-shot consume semantics', () {
      final store = InMemoryDeferredDeepLinkStore();
      expect(store.pendingRoute, isNull);
      store.setPendingRoute('/notifications');
      expect(store.pendingRoute, '/notifications');
      expect(store.consumePendingRoute(), '/notifications');
      expect(store.pendingRoute, isNull);
      store
        ..setPendingRoute('/wallet')
        ..clear();
      expect(store.consumePendingRoute(), isNull);
    });
  });
}
