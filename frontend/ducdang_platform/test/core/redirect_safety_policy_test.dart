import 'package:ducdang_platform/core.dart';
import 'package:flutter_test/flutter_test.dart';

void main() {
  group('RedirectSafetyPolicy', () {
    const policy = RedirectSafetyPolicy(
      allowedExactPaths: {'/home', '/wallet', '/legal/terms'},
      allowedPrefixes: ['/orders/'],
      disallowedPaths: {'/login'},
      defaultDestination: '/home',
    );

    test('allows allowlisted relative paths and blocks open redirects', () {
      expect(policy.sanitize('/wallet'), '/wallet');
      expect(policy.sanitize('/orders/ord_123'), '/orders/ord_123');
      expect(policy.sanitize('https://evil.test/phish'), isNull);
      expect(policy.sanitize('//evil.test/phish'), isNull);
      expect(policy.sanitize('/../secret'), isNull);
      expect(policy.sanitize('/login'), isNull);
      expect(policy.resolveOrDefault('javascript:alert(1)'), '/home');
    });
  });
}
