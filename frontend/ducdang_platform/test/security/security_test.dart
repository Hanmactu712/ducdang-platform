import 'dart:async';

import 'package:ducdang_platform/core.dart';
import 'package:ducdang_platform/security.dart';
import 'package:flutter/services.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:material_ui/material_ui.dart';

class _FakeLocalAuth implements LocalAuthAdapter {
  @override
  Future<bool> authenticate({required String localizedReason}) async => true;
}

class _FakeScreenProtectionService implements ScreenProtectionService {
  final List<bool> calls = <bool>[];
  final StreamController<bool> controller = StreamController<bool>.broadcast();

  @override
  Future<void> setProtected({required bool enabled}) async {
    calls.add(enabled);
  }

  @override
  Stream<bool> get captureStateChanges => controller.stream;

  Future<void> close() => controller.close();
}

void main() {
  test(
    'PlatformInputValidators validates email, VN hotline, MST, TOTP, non-empty',
    () {
      expect(PlatformInputValidators.isValidEmail('user@example.com'), isTrue);
      expect(PlatformInputValidators.isValidEmail('bad-email'), isFalse);
      expect(
        PlatformInputValidators.isValidVietnameseHotline('+84901234567'),
        isTrue,
      );
      expect(
        PlatformInputValidators.isValidVietnameseEnterpriseCode(
          '0123456789-001',
        ),
        isTrue,
      );
      expect(
        PlatformInputValidators.isValidVietnameseEnterpriseCode('12345'),
        isFalse,
      );
      expect(PlatformInputValidators.isValidTotpCode('123456'), isTrue);
      expect(PlatformInputValidators.isValidTotpCode('12a456'), isFalse);
      expect(PlatformInputValidators.isNonEmptyTrimmed('  ok '), isTrue);
      expect(PlatformInputValidators.isNonEmptyTrimmed('   '), isFalse);
    },
  );

  test(
    'SecureUrlHelper blocks javascript:, data:, and cleartext http in release',
    () {
      const helper = SecureUrlHelper(
        safetyPolicy: RedirectSafetyPolicy(
          allowedExactPaths: {'/home'},
          defaultDestination: '/home',
        ),
        isDebugBuild: false,
      );
      expect(helper.validateExternalUrl('javascript:alert(1)'), isNull);
      expect(helper.validateExternalUrl('data:text/html,hi'), isNull);
      expect(helper.validateExternalUrl('http://example.com'), isNull);
      expect(
        helper.validateExternalUrl('https://online.gov.vn/Home/WebDetails/1'),
        isNotNull,
      );
    },
  );

  test('ScreenProtectionConfig defaults to platform.security/* and accepts overrides', () {
    const defaultCfg = ScreenProtectionConfig();
    expect(defaultCfg.methodChannelName, 'platform.security/screen_protection');
    expect(defaultCfg.eventChannelName, 'platform.security/screen_capture');

    const hostCfg = ScreenProtectionConfig(
      methodChannelName: 'com.example.host/screen_protection',
      eventChannelName: 'com.example.host/screen_capture',
    );
    expect(hostCfg.methodChannelName, 'com.example.host/screen_protection');
  });

  testWidgets(
    'InactivityLockGate suppresses lock overlay when isBypassActive is true',
    (tester) async {
      var now = DateTime.utc(2026, 12, 27);
      var bypassed = true;

      await tester.pumpWidget(
        MaterialApp(
          home: InactivityLockGate(
            isAuthenticated: true,
            localAuth: _FakeLocalAuth(),
            onForceRelogin: () {},
            inactivityThreshold: const Duration(minutes: 5),
            clock: () => now,
            isWebOverride: false,
            isBypassActive: () => bypassed,
            child: const Text('Content'),
          ),
        ),
      );

      tester.binding.handleAppLifecycleStateChanged(AppLifecycleState.paused);
      now = now.add(const Duration(minutes: 10));
      tester.binding.handleAppLifecycleStateChanged(AppLifecycleState.resumed);
      await tester.pump();
      expect(find.text('Session locked due to inactivity'), findsNothing);

      bypassed = false;
      tester.binding.handleAppLifecycleStateChanged(AppLifecycleState.paused);
      now = now.add(const Duration(minutes: 10));
      tester.binding.handleAppLifecycleStateChanged(AppLifecycleState.resumed);
      await tester.pump();
      expect(find.text('Session locked due to inactivity'), findsOneWidget);
    },
  );

  testWidgets('ScreenProtectionGate enables protection and hides on capture', (
    tester,
  ) async {
    final service = _FakeScreenProtectionService();
    addTearDown(service.close);

    await tester.pumpWidget(
      MaterialApp(
        home: ScreenProtectionGate(
          service: service,
          child: const Text('Sensitive'),
        ),
      ),
    );
    expect(service.calls, [true]);
    expect(find.text('Screen hidden during recording'), findsNothing);

    service.controller.add(true);
    await tester.pump();
    expect(find.text('Screen hidden during recording'), findsOneWidget);

    service.controller.add(false);
    await tester.pump();
    await tester.pump();
    expect(find.text('Screen hidden during recording'), findsNothing);

    await tester.pumpWidget(const SizedBox.shrink());
    expect(service.calls, [true, false]);
  });

  test(
    'MethodChannelScreenProtectionService handles web and missing plugin',
    () async {
      final webSvc = MethodChannelScreenProtectionService(isWebOverride: true);
      await webSvc.setProtected(enabled: true);
      expect(await webSvc.captureStateChanges.isEmpty, isTrue);

      TestDefaultBinaryMessengerBinding.instance.defaultBinaryMessenger
          .setMockMethodCallHandler(
            const MethodChannel('platform.security/screen_protection'),
            (call) async => throw MissingPluginException(),
          );
      addTearDown(() {
        TestDefaultBinaryMessengerBinding.instance.defaultBinaryMessenger
            .setMockMethodCallHandler(
              const MethodChannel('platform.security/screen_protection'),
              null,
            );
      });
      final mobileSvc = MethodChannelScreenProtectionService(
        isWebOverride: false,
      );
      await mobileSvc.setProtected(enabled: true);
      expect(mobileSvc.captureStateChanges, isA<Stream<bool>>());
    },
  );

  test(
    'SecureUrlHelper enforces allowedHosts and rejects userinfo/empty',
    () async {
      const helper = SecureUrlHelper(
        safetyPolicy: RedirectSafetyPolicy(
          allowedExactPaths: {'/home'},
          defaultDestination: '/home',
        ),
        isDebugBuild: false,
      );
      expect(helper.validateExternalUrl(null), isNull);
      expect(helper.validateExternalUrl('   '), isNull);
      expect(
        helper.validateExternalUrl('https://user:pass@online.gov.vn/x'),
        isNull,
      );
      expect(
        helper.validateExternalUrl(
          'https://evil.test/x',
          allowedHosts: {'online.gov.vn'},
        ),
        isNull,
      );
      expect(
        helper.validateExternalUrl(
          'https://online.gov.vn/x',
          allowedHosts: {'online.gov.vn'},
        ),
        isNotNull,
      );
      expect(
        await helper.launchSafeExternalUrl('javascript:alert(1)'),
        isFalse,
      );
    },
  );
}
