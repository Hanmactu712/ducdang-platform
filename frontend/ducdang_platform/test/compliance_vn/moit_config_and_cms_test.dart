import 'package:ducdang_platform/compliance_vn.dart';
import 'package:flutter_test/flutter_test.dart';

LegalEntityProfile _validEntity({Uri? verificationUrl}) => LegalEntityProfile(
      legalName: 'Example LLC',
      enterpriseCode: '0123456789',
      issuedDate: '2026-01-01',
      issuingAuthority: 'DPI HCMC',
      registeredAddress: '123 Test St, HCMC',
      hotline: '+842800000000',
      supportEmail: 'support@example.invalid',
      copyrightHolder: 'Example LLC',
      moitVerificationUrl: verificationUrl,
    );

void main() {
  group('MoitConfigValidator', () {
    test('notRequired skips checks', () {
      expect(
        () => MoitConfigValidator.validate(
          mode: MoitComplianceMode.notRequired,
          entity: const LegalEntityProfile(),
          availableDisclosures: const {},
          isDebugBuild: false,
        ),
        returnsNormally,
      );
    });

    test(
        'pendingReview validates all entity fields and 7 disclosures without verification URL',
        () {
      expect(
        () => MoitConfigValidator.validate(
          mode: MoitComplianceMode.pendingReview,
          entity: _validEntity(),
          availableDisclosures: DisclosureType.values.toSet(),
          isDebugBuild: false,
        ),
        returnsNormally,
      );

      expect(
        () => MoitConfigValidator.validate(
          mode: MoitComplianceMode.pendingReview,
          entity: const LegalEntityProfile(legalName: 'Only Name'),
          availableDisclosures: {DisclosureType.generalTerms},
          isDebugBuild: false,
        ),
        throwsA(isA<MoitConfigValidationException>()),
      );
    });

    test('approved requires https://online.gov.vn/... verification URL', () {
      expect(
        () => MoitConfigValidator.validate(
          mode: MoitComplianceMode.approved,
          entity: _validEntity(
            verificationUrl: Uri.parse('https://evil.test/fake'),
          ),
          availableDisclosures: DisclosureType.values.toSet(),
          isDebugBuild: false,
        ),
        throwsA(isA<MoitConfigValidationException>()),
      );

      expect(
        () => MoitConfigValidator.validate(
          mode: MoitComplianceMode.approved,
          entity: _validEntity(
            verificationUrl:
                Uri.parse('https://online.gov.vn/Home/WebDetails/12345'),
          ),
          availableDisclosures: DisclosureType.values.toSet(),
          isDebugBuild: false,
        ),
        returnsNormally,
      );
    });
  });

  group('RemoteCmsPolicyDocumentProvider & store-safe fallback', () {
    test(
        'rejects non-HTTPS or non-allow-listed origin and falls back to bundled asset',
        () async {
      final bundled = BundledPolicyDocumentProvider(
        loader: (type, localeCode, storeSafeMobile) async => PolicyDocument(
          type: type,
          localeCode: localeCode,
          title: 'Bundled Terms',
          version: '1.0',
          effectiveDateIso: '2026-12-27',
          markdownBody: '# Safe Markdown',
          isStoreSafeVariant: storeSafeMobile,
          needsLegalReview: true,
        ),
      );
      final cms = RemoteCmsPolicyDocumentProvider(
        allowedOrigins: const {'cms.example.com'},
        fetcher: (uri) async => '<script>alert(1)</script>## Heading',
        fallback: bundled,
      );

      final doc = await cms.loadDocument(
        DisclosureType.generalTerms,
        localeCode: 'en',
        remoteUrl: Uri.parse('http://evil.test/terms.md'),
      );
      expect(doc.title, 'Bundled Terms');

      final stripped = RemoteCmsPolicyDocumentProvider.stripUnsafeHtml(
        'Hello <script>alert(1)</script><iframe src="x"></iframe> **World**',
      );
      expect(stripped, isNot(contains('<script')));
      expect(stripped, isNot(contains('<iframe')));
      expect(stripped, contains('**World**'));
    });
  });
}
