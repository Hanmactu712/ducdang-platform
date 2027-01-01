import 'package:ducdang_platform/core.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:material_ui/material_ui.dart';

void main() {
  group('MonitoringFacade & Observers', () {
    test('HttpOtlpMonitoringSink rejects cleartext http in release mode', () {
      expect(
        () => HttpOtlpMonitoringSink(
          endpoint: Uri.parse('http://otel.example.com/v1/logs'),
          sender: (_, _) async {},
          isDebugBuild: false,
        ),
        throwsA(isA<PlatformConfigValidationException>()),
      );
    });

    test('HttpOtlpMonitoringSink forwards sanitized payloads', () async {
      Map<String, Object?>? captured;
      final sink = HttpOtlpMonitoringSink(
        endpoint: Uri.parse('https://otel.example.com/v1/logs'),
        sender: (_, payload) async {
          captured = payload;
        },
        isDebugBuild: false,
      );

      await sink.recordEvent(
        MonitoringEvent(
          name: 'checkout_failed',
          severity: LogLevel.error,
          timestampUtc: DateTime.utc(2026, 12, 27),
          attributes: const {'email': 'a@b.com', 'step': 'submit'},
        ),
      );

      expect(captured, isNotNull);
      expect(captured.toString(), isNot(contains('a@b.com')));
    });

    test(
      'MonitoringFacade delegates errors, events, breadcrumbs, and userId',
      () async {
        final ring = RingBufferMonitoringSink();
        final facade = MonitoringFacade(sinks: [ring])
          ..setUserId('pseudo-123')
          ..addBreadcrumb('opened /legal/terms');
        await facade.recordEvent(
          'view_legal',
          attributes: const {'locale': 'en'},
        );
        await facade.recordError(
          Exception('secret alice@example.com'),
          StackTrace.current,
        );

        expect(ring.events.length, 1);
        expect(ring.errors.length, 1);
        expect(ring.errors.first, isNot(contains('alice@example.com')));
        expect(ring.breadcrumbs.length, 1);
      },
    );

    test('PlatformNavigationObserver emits route breadcrumbs', () {
      final ring = RingBufferMonitoringSink();
      final facade = MonitoringFacade(sinks: [ring]);
      PlatformNavigationObserver(monitoring: facade).didPush(
        MaterialPageRoute<void>(
          settings: const RouteSettings(name: '/wallet'),
          builder: (_) => const SizedBox.shrink(),
        ),
        null,
      );
      expect(ring.breadcrumbs.single, contains('/wallet'));
    });

    test(
      'StartupPerformanceTracker records deterministic marks via ClockProvider',
      () {
        var now = DateTime.utc(2026, 12, 27);
        final tracker = StartupPerformanceTracker(clock: () => now)
          ..mark('boot_start');
        now = now.add(const Duration(milliseconds: 120));
        tracker.mark('first_frame');

        expect(
          tracker.elapsedBetween('boot_start', 'first_frame'),
          const Duration(milliseconds: 120),
        );
      },
    );
  });
}
