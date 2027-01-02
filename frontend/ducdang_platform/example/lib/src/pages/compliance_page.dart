import 'package:ducdang_platform/ducdang_platform.dart';
import 'package:flutter_bloc/flutter_bloc.dart';
import 'package:go_router/go_router.dart';
import 'package:material_ui/material_ui.dart';

import '../showcase_services.dart';
import '../widgets/showcase_section.dart';

/// Showcases `compliance_vn.dart`: 3-state MoIT footer, badge, Legal Hub, and 7 disclosures.
class CompliancePage extends StatefulWidget {
  /// Creates a [CompliancePage].
  const new({required this.services, super.key});

  /// Shared sandbox services.
  final ShowcaseServices services;

  @override
  State<CompliancePage> createState() => _CompliancePageState();
}

class _CompliancePageState extends State<CompliancePage> {
  MoitComplianceMode _mode = MoitComplianceMode.approved;
  bool _storeSafeMobile = false;
  DisclosureType _activeDisclosure = DisclosureType.generalTerms;

  void _reloadPolicy(DisclosureType type) {
    setState(() => _activeDisclosure = type);
    widget.services.policyDocumentCubit.load(
      type,
      localeCode: widget.services.localeCubit.state.language.languageCode,
      storeSafeMobile: _storeSafeMobile,
    );
  }

  String _validateMoitConfig() {
    try {
      MoitConfigValidator.validate(
        mode: _mode,
        entity: widget.services.sampleEntity,
        availableDisclosures: DisclosureType.values.toSet(),
      );
      return 'VALID for mode "${_mode.name}" (all 7 disclosures present).';
    } on MoitConfigValidationException catch (e) {
      return 'INVALID: ${e.missingOrInvalidFields.join(', ')}';
    }
  }

  @override
  Widget build(BuildContext context) {
    final semantic =
        Theme.of(context).extension<PlatformSemanticColors>() ??
        PlatformSemanticColors.light;

    return CanonicalConstrainedFeed(
      maxWidth: 1080,
      children: [
        // 1. 3-State MoIT Mode Switcher & Live Footer
        ShowcaseSection(
          title: '3-State MoitLegalFooter & MoitConfigValidator',
          subtitle:
              'Switch between notRequired, pendingReview, and approved modes.',
          barrelTag: 'compliance_vn.dart',
          child: Column(
            crossAxisAlignment: CrossAxisAlignment.stretch,
            children: [
              Wrap(
                spacing: PlatformSpacing.sm,
                runSpacing: PlatformSpacing.sm,
                children: [
                  for (final mode in MoitComplianceMode.values)
                    ChoiceChip(
                      label: Text(mode.name),
                      selected: _mode == mode,
                      onSelected: (_) => setState(() => _mode = mode),
                    ),
                  FilterChip(
                    label: const Text('Store-safe Mobile Variant'),
                    selected: _storeSafeMobile,
                    onSelected: (v) {
                      setState(() => _storeSafeMobile = v);
                      _reloadPolicy(_activeDisclosure);
                    },
                  ),
                ],
              ),
              const SizedBox(height: PlatformSpacing.sm),
              PlatformBanner(
                tone: PlatformBannerTone.success,
                message: _validateMoitConfig(),
              ),
              const SizedBox(height: PlatformSpacing.md),
              DecoratedBox(
                decoration: BoxDecoration(
                  border: Border.all(color: Theme.of(context).dividerColor),
                  borderRadius: BorderRadius.circular(PlatformRadii.md),
                ),
                child: Padding(
                  padding: const EdgeInsets.all(PlatformSpacing.sm),
                  child: _mode == MoitComplianceMode.notRequired
                      ? const Padding(
                          padding: EdgeInsets.all(PlatformSpacing.md),
                          child: Text(
                            'MoitLegalFooter renders empty (notRequired mode).',
                            textAlign: TextAlign.center,
                          ),
                        )
                      : MoitLegalFooter(
                          mode: _mode,
                          entity: widget.services.sampleEntity,
                          onOpenDisclosure: (type) =>
                              context.push('/preview/legal/${type.name}'),
                        ),
                ),
              ),
            ],
          ),
        ),
        const SizedBox(height: PlatformSpacing.lg),

        // 2. Badge & Compact Entry
        ShowcaseSection(
          title: 'MoitBadgeButton & MoitCompactLegalEntry',
          subtitle: 'Self-hosted Ministry of Industry and Trade seal and compact nav slot.',
          barrelTag: 'compliance_vn.dart',
          child: Wrap(
            spacing: PlatformSpacing.lg,
            runSpacing: PlatformSpacing.md,
            crossAxisAlignment: WrapCrossAlignment.center,
            children: [
              MoitBadgeButton(
                verificationUrl:
                    widget.services.sampleEntity.moitVerificationUrl!,
              ),
              MoitCompactLegalEntry(
                label: 'Legal & Compliance Info',
                onTap: () => context.push('/preview/legal'),
              ),
              PlatformButton(
                label: 'Open LegalInformationHubView',
                onPressed: () => context.push('/preview/legal'),
              ),
            ],
          ),
        ),
        const SizedBox(height: PlatformSpacing.lg),

        // 3. All 7 Disclosure Documents & PolicyDocumentCubit
        ShowcaseSection(
          title: '7 Mandatory Disclosure Screens & PolicyDocumentCubit',
          subtitle: 'Inspect Markdown disclosure documents inline or launch full-screen.',
          barrelTag: 'compliance_vn.dart',
          child: Column(
            crossAxisAlignment: CrossAxisAlignment.stretch,
            children: [
              Wrap(
                spacing: PlatformSpacing.sm,
                runSpacing: PlatformSpacing.sm,
                children: [
                  for (final type in DisclosureType.values)
                    ChoiceChip(
                      label: Text(type.defaultTitle),
                      selected: _activeDisclosure == type,
                      onSelected: (_) => _reloadPolicy(type),
                    ),
                ],
              ),
              const SizedBox(height: PlatformSpacing.sm),
              Align(
                alignment: Alignment.centerLeft,
                child: PlatformButton(
                  label: 'Open Full-Screen PolicyDisclosureView',
                  variant: PlatformButtonVariant.secondary,
                  icon: Icons.open_in_new,
                  onPressed: () =>
                      context.push('/preview/legal/${_activeDisclosure.name}'),
                ),
              ),
              const SizedBox(height: PlatformSpacing.md),
              SizedBox(
                height: 320,
                child: DecoratedBox(
                  decoration: BoxDecoration(
                    border: Border.all(color: Theme.of(context).dividerColor),
                    borderRadius: BorderRadius.circular(PlatformRadii.md),
                  ),
                  child: ClipRRect(
                    borderRadius: BorderRadius.circular(PlatformRadii.md),
                    child:
                        BlocBuilder<
                          PolicyDocumentCubit,
                          AsyncViewState<PolicyDocument>
                        >(
                          builder: (context, state) {
                            return PlatformAsyncStateView<PolicyDocument>(
                              state: state,
                              onRetry: () => _reloadPolicy(_activeDisclosure),
                              builder: (context, doc) => PolicyDisclosureView(
                                document: doc,
                                entity: widget.services.sampleEntity,
                              ),
                            );
                          },
                        ),
                  ),
                ),
              ),
              const SizedBox(height: PlatformSpacing.xs),
              Text(
                'RemoteCmsPolicyDocumentProvider also strips unsafe HTML '
                '(<script>, <iframe>, raw tags) before rendering.',
                style: Theme.of(context).textTheme.bodySmall?.copyWith(
                  color: semantic.info,
                ),
              ),
            ],
          ),
        ),
      ],
    );
  }
}
