import 'package:ducdang_platform/compliance_vn.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:material_ui/material_ui.dart';

class _ThrowingProvider implements PolicyDocumentProvider {
  @override
  Future<PolicyDocument> loadDocument(
    DisclosureType type, {
    required String localeCode,
    bool storeSafeMobile = false,
  }) async => throw StateError('offline');
}

void main() {
  const entity = LegalEntityProfile(
    legalName: 'Acme VN LLC',
    enterpriseCode: '0123456789',
    issuedDate: '2026-01-01',
    issuingAuthority: 'DPI HCMC',
    registeredAddress: '123 Test St',
    hotline: '+842800000000',
    supportEmail: 'support@example.invalid',
    copyrightHolder: 'Acme VN LLC',
  );

  test('ComplianceRouteModule marks hub and all 7 disclosures public', () {
    final module = ComplianceRouteModule(
      hubBuilder: (_) => const SizedBox.shrink(),
      disclosureBuilder: (_, _) => const SizedBox.shrink(),
    );
    expect(module.routes.length, 8);
    expect(module.routes.every((r) => r.isPublicLegalRoute), isTrue);
  });

  test(
    'PolicyDocumentCubit transitions loading -> success and failure',
    () async {
      final cubit = PolicyDocumentCubit(
        provider: const BundledPolicyDocumentProvider(),
      );
      await cubit.load(
        DisclosureType.paymentPolicy,
        localeCode: 'en',
        storeSafeMobile: true,
      );
      expect(cubit.state.data?.isStoreSafeVariant, isTrue);
      expect(cubit.state.data?.markdownBody, isNot(contains('VNPay')));
      expect(cubit.state.data?.markdownBody, isNot(contains('Stripe')));
      await cubit.close();

      final failingCubit = PolicyDocumentCubit(provider: _ThrowingProvider());
      await failingCubit.load(DisclosureType.generalTerms, localeCode: 'en');
      expect(failingCubit.state.errorCode, 'POLICY_LOAD_FAILED');
      await failingCubit.close();
    },
  );

  testWidgets(
    'LegalInformationHubView and MoitCompactLegalEntry render cleanly',
    (tester) async {
      DisclosureType? opened;
      var tappedCompact = false;

      await tester.pumpWidget(
        MaterialApp(
          home: Column(
            children: [
              Expanded(
                child: LegalInformationHubView(
                  mode: MoitComplianceMode.approved,
                  storeSafeMobile: true,
                  entity: LegalEntityProfile(
                    legalName: entity.legalName,
                    enterpriseCode: entity.enterpriseCode,
                    issuedDate: entity.issuedDate,
                    issuingAuthority: entity.issuingAuthority,
                    registeredAddress: entity.registeredAddress,
                    hotline: entity.hotline,
                    supportEmail: entity.supportEmail,
                    copyrightHolder: entity.copyrightHolder,
                    moitVerificationUrl: Uri.parse(
                      'https://online.gov.vn/Home/WebDetails/1',
                    ),
                  ),
                  onOpenDisclosure: (t) => opened = t,
                ),
              ),
              MoitCompactLegalEntry(onTap: () => tappedCompact = true),
            ],
          ),
        ),
      );
      await tester.drag(find.byType(ListView), const Offset(0, -600));
      await tester.pumpAndSettle();
      expect(find.byType(MoitBadgeButton), findsOneWidget);
      expect(find.textContaining('Support:'), findsNothing);
      await tester.drag(find.byType(ListView), const Offset(0, 600));
      await tester.pumpAndSettle();
      await tester.tap(find.text(DisclosureType.generalTerms.defaultTitle));
      expect(opened, DisclosureType.generalTerms);
      await tester.tap(find.text('Legal & Info'));
      expect(tappedCompact, isTrue);
    },
  );

  testWidgets(
    'MoitLegalFooter omits badge in pendingReview and renders in approved',
    (tester) async {
      await tester.pumpWidget(
        MaterialApp(
          home: Scaffold(
            body: SingleChildScrollView(
              child: MoitLegalFooter(
                mode: MoitComplianceMode.pendingReview,
                entity: entity,
                onOpenDisclosure: (_) {},
              ),
            ),
          ),
        ),
      );
      expect(find.byType(MoitBadgeButton), findsNothing);
      expect(find.text('Acme VN LLC'), findsOneWidget);

      await tester.pumpWidget(
        MaterialApp(
          home: Scaffold(
            body: SingleChildScrollView(
              child: MoitLegalFooter(
                mode: MoitComplianceMode.approved,
                entity: LegalEntityProfile(
                  legalName: entity.legalName,
                  enterpriseCode: entity.enterpriseCode,
                  issuedDate: entity.issuedDate,
                  issuingAuthority: entity.issuingAuthority,
                  registeredAddress: entity.registeredAddress,
                  hotline: entity.hotline,
                  supportEmail: entity.supportEmail,
                  copyrightHolder: entity.copyrightHolder,
                  moitVerificationUrl: Uri.parse(
                    'https://online.gov.vn/Home/WebDetails/1',
                  ),
                ),
                onOpenDisclosure: (_) {},
              ),
            ),
          ),
        ),
      );
      expect(find.byType(MoitBadgeButton), findsOneWidget);
    },
  );

  testWidgets(
    'PolicyDisclosureView renders contact info business hours and dispute SLA',
    (tester) async {
      const doc = PolicyDocument(
        type: DisclosureType.contactInformation,
        localeCode: 'en',
        title: 'Contact Information',
        version: '1.0',
        effectiveDateIso: '2026-12-27',
        markdownBody: '# Contact',
      );
      await tester.pumpWidget(
        const MaterialApp(
          home: PolicyDisclosureView(document: doc, entity: entity),
        ),
      );
      expect(find.textContaining('Mon–Fri'), findsOneWidget);
      expect(find.textContaining('7 business days'), findsOneWidget);
    },
  );

  test('RemoteCmsPolicyDocumentProvider strips HTML and falls back on untrusted/error', () async {
    final cms = RemoteCmsPolicyDocumentProvider(
      allowedOrigins: const {'policies.example.com'},
      fetcher: (uri) async {
        if (uri.path.contains('fail')) throw StateError('network');
        return '<h1>Hi</h1><script>alert(1)</script><iframe src="x"></iframe>Safe body';
      },
      fallback: const BundledPolicyDocumentProvider(),
    );

    final ok = await cms.loadDocument(
      DisclosureType.generalTerms,
      localeCode: 'en',
      remoteUrl: Uri.parse('https://policies.example.com/terms.md'),
    );
    expect(ok.markdownBody, isNot(contains('<script')));
    expect(ok.markdownBody, isNot(contains('<iframe')));
    expect(ok.markdownBody, contains('Safe body'));

    final untrusted = await cms.loadDocument(
      DisclosureType.generalTerms,
      localeCode: 'en',
      remoteUrl: Uri.parse('http://evil.test/terms.md'),
    );
    expect(untrusted.needsLegalReview, isTrue);

    final failed = await cms.loadDocument(
      DisclosureType.generalTerms,
      localeCode: 'en',
      remoteUrl: Uri.parse('https://policies.example.com/fail.md'),
    );
    expect(failed.needsLegalReview, isTrue);

    for (final t in DisclosureType.values) {
      expect(t.routePath, startsWith('/legal/'));
      expect(t.defaultTitle, isNotEmpty);
    }
    expect(entity.props.length, greaterThan(5));
  });
}
