import 'package:ducdang_platform/core.dart';
import 'package:flutter_test/flutter_test.dart';

void main() {
  test(
    'PlatformLogger + PiiSanitizer + MonitoringFacade p95 overhead <= 1ms',
    () async {
      final logSink = RingBufferLogSink();
      final logger = PlatformLogger(name: 'bench', sinks: [logSink]);
      final monSink = RingBufferMonitoringSink();
      final facade = MonitoringFacade(sinks: [monSink]);

      final durationsUs = <int>[];
      final sw = Stopwatch();
      for (var i = 0; i < 200; i++) {
        sw
          ..reset()
          ..start();
        logger.info(
          'Request $i user=test@example.com token=Bearer eyJaaa.bbb.ccc',
          attributes: const {'route': '/wallet', 'status': 200},
        );
        facade.addBreadcrumb('tick_$i');
        sw.stop();
        durationsUs.add(sw.elapsedMicroseconds);
      }
      durationsUs.sort();
      final p95Us = durationsUs[(durationsUs.length * 0.95).floor() - 1];
      expect(
        p95Us,
        lessThanOrEqualTo(1000),
        reason: 'p95=${p95Us}us exceeded 1ms budget',
      );
    },
  );
}
