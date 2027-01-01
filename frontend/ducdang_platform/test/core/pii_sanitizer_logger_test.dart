import 'package:ducdang_platform/core.dart';
import 'package:flutter_test/flutter_test.dart';

void main() {
  group('PiiSanitizer & PlatformLogger', () {
    test('redacts emails, phones, Bearer JWTs, OTP codes, and secret keys', () {
      const sample =
          'user=alice@example.com phone=+84901234567 auth=Bearer eyJhbGciOiJIUzI1NiJ9.abc.def otp=123456 key=sk_live_1234567890abcdef';
      final cleaned = PiiSanitizer.sanitizeText(sample);

      expect(cleaned, isNot(contains('alice@example.com')));
      expect(cleaned, isNot(contains('+84901234567')));
      expect(cleaned, isNot(contains('eyJhbGciOiJIUzI1NiJ9')));
      expect(cleaned, isNot(contains('123456')));
      expect(cleaned, isNot(contains('sk_live_1234567890abcdef')));

      final attrs = PiiSanitizer.sanitizeAttributes({
        'email': 'bob@example.com',
        'password': 'secret-password',
        'client_secret': 'cs_123',
        'safe': 'hello',
      });
      expect(attrs['email'], isNot('bob@example.com'));
      expect(attrs['password'], '***REDACTED***');
      expect(attrs['client_secret'], '***REDACTED***');
      expect(attrs['safe'], 'hello');
    });

    test('PlatformLogger writes sanitized entries to RingBufferLogSink', () {
      final sink = RingBufferLogSink(capacity: 2);
      PlatformLogger(
          name: 'test',
          sinks: [sink],
          clock: () => DateTime.utc(2026, 12, 27),
        )
        ..info('Login for user@example.com')
        ..warning('Retry 1')
        ..error('Failure Bearer eyJaaa.bbb.ccc');

      final entries = sink.snapshot;
      expect(entries.length, 2);
      expect(entries.last.message, isNot(contains('eyJaaa.bbb.ccc')));
    });
  });
}
