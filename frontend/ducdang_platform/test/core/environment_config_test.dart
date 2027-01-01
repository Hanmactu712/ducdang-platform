import 'package:ducdang_platform/core.dart';
import 'package:flutter_test/flutter_test.dart';

void main() {
  group('EnvironmentConfig.validate', () {
    test('accepts HTTPS endpoints and safe public flags in release mode', () {
      final config = EnvironmentConfig.validate(
        flavor: AppEnvironmentFlavor.prod,
        endpoints: ServiceEndpointsConfig.create(
          services: const {'api': 'https://api.example.com'},
          isDebugBuild: false,
        ),
        publicFlags: const {'FEATURE_CHAT': 'true', 'LOCALE_DEFAULT': 'en'},
        isDebugBuild: false,
      );

      expect(config.flavor, AppEnvironmentFlavor.prod);
      expect(config.endpoints.urlFor('api'), 'https://api.example.com');
    });

    test('fails fast on cleartext http endpoint in release mode', () {
      expect(
        () => ServiceEndpointsConfig.create(
          services: const {'api': 'http://api.example.com'},
          isDebugBuild: false,
        ),
        throwsA(isA<PlatformConfigValidationException>()),
      );
    });

    test(
      'rejects all 8 forbidden server-secret key patterns case-insensitively',
      () {
        const forbiddenKeys = [
          'PAYMENT_SECRET',
          'secret_flag',
          'my_private_key',
          'Api_Secret',
          'signing_key_v1',
          'oauth_client_secret',
          'SUPABASE_SERVICE_ROLE_KEY',
          'stripe_webhook_secret',
        ];

        for (final key in forbiddenKeys) {
          expect(
            () => EnvironmentConfig.validate(
              flavor: AppEnvironmentFlavor.staging,
              endpoints: ServiceEndpointsConfig.create(
                services: const {'api': 'https://staging.example.com'},
                isDebugBuild: false,
              ),
              publicFlags: {key: 'value'},
              isDebugBuild: false,
            ),
            throwsA(isA<PlatformConfigValidationException>()),
            reason: 'Expected forbidden key "$key" to be rejected',
          );
        }
      },
    );
  });
}
