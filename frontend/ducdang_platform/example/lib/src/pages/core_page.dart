import 'dart:convert';
import 'dart:typed_data';

import 'package:ducdang_platform/ducdang_platform.dart';
import 'package:material_ui/material_ui.dart';

import '../showcase_services.dart';
import '../widgets/showcase_section.dart';

/// Interactive playgrounds for non-visual utilities in `core.dart`.
class CorePage extends StatefulWidget {
  /// Creates a [CorePage].
  const new({required this.services, super.key});

  /// Shared sandbox services.
  final ShowcaseServices services;

  @override
  State<CorePage> createState() => _CorePageState();
}

class _CorePageState extends State<CorePage> {
  final TextEditingController _piiController = TextEditingController(
    text: 'User john.doe@example.com phone 0901234567 token Bearer eyJhbGciOiJIUzI1NiJ9',
  );
  final TextEditingController _redirectController = TextEditingController(
    text: '/preview/legal/privacyPolicy',
  );
  final TextEditingController _clipboardController = TextEditingController(
    text: 'ORDER-REF-2027-01',
  );

  String _sanitizedOutput = '';
  String _redirectOutput = '';
  String _clipboardOutput = 'Tap Copy to test security screening.';
  String _exportOutput = 'No export executed yet.';
  String _vaultStatus = 'Vault empty';
  List<String> _vaultKeys = const <String>[];
  String _idempotencyKey = IdempotencyKey.generate();
  TraceContext _trace = TraceContextGenerator.generate();
  bool _isWebPlatform = true;
  String _billingMode = StoreCompliancePolicy.webCheckoutMode;
  String _configCheckResult = 'Tap Validate to run EnvironmentConfig.validate';
  final Debouncer _debouncer = Debouncer(const Duration(milliseconds: 300));
  String _debouncedText = '(type to test Debouncer)';
  int _debounceCount = 0;

  @override
  void initState() {
    super.initState();
    _sanitizedOutput = PiiSanitizer.sanitizeText(_piiController.text);
    _redirectOutput =
        widget.services.redirectPolicy.sanitize(_redirectController.text) ??
        'REJECTED → fallback: ${widget.services.redirectPolicy.defaultDestination}';
  }

  @override
  void dispose() {
    _debouncer.dispose();
    _piiController.dispose();
    _redirectController.dispose();
    _clipboardController.dispose();
    super.dispose();
  }

  Future<void> _seedAndMigrateVault() async {
    final vault = widget.services.vault;
    await vault.write('v1:auth:session_token', 'demo-legacy-token');
    await vault.write('v1:auth:device_id', 'device-01');
    final helper = VaultKeyMigrationHelper(
      vault: vault,
      policy: const VaultKeyMigrationPolicy(
        namespace: 'auth',
        currentVersion: 2,
        legacyPrefixes: <String>['v1'],
      ),
    );
    final migrated = await helper.migrateIfNeeded();
    final keys = (await vault.listKeys()).toList(growable: false);
    setState(() {
      _vaultKeys = keys;
      _vaultStatus = 'Migrated $migrated legacy key(s) from v1 → v2.';
    });
  }

  Future<void> _wipeVault() async {
    final helper = VaultKeyMigrationHelper(
      vault: widget.services.vault,
      policy: const VaultKeyMigrationPolicy(
        namespace: 'auth',
        currentVersion: 2,
        legacyPrefixes: <String>['v1'],
      ),
    );
    await helper.wipeNamespaceAndRekey();
    final keys = (await widget.services.vault.listKeys()).toList(
      growable: false,
    );
    setState(() {
      _vaultKeys = keys;
      _vaultStatus = 'Namespace "auth" wiped cleanly.';
    });
  }

  void _validateConfig({required bool injectSecret}) {
    try {
      final endpoints = ServiceEndpointsConfig.create(
        services: const <String, String>{
          'api': 'https://api.example.com',
          'ws': 'wss://ws.example.com',
        },
        isDebugBuild: false,
      );
      final cfg = EnvironmentConfig.validate(
        flavor: AppEnvironmentFlavor.prod,
        endpoints: endpoints,
        topologyMode: EndpointTopologyMode.singleGateway,
        isDebugBuild: false,
        publicFlags: <String, String>{
          'PUBLIC_REGION': 'ap-southeast-1',
          if (injectSecret) 'API_SECRET': 'never-allowed',
        },
      );
      setState(() {
        _configCheckResult =
            'VALID (${cfg.flavor.name}, ${cfg.topologyMode.name}, '
            'api=${cfg.endpoints.urlFor("api")})';
      });
    } on PlatformConfigValidationException catch (e) {
      setState(() {
        _configCheckResult = 'REJECTED: ${e.violations.join(' | ')}';
      });
    }
  }

  Future<void> _testClipboard(ClipboardContentKind kind) async {
    final res = await widget.services.clipboardService.copyText(
      _clipboardController.text,
      kind: kind,
    );
    setState(() {
      _clipboardOutput = switch (res) {
        ClipboardCopySuccess() =>
          'ALLOWED (${kind.name}) — written to clipboard.',
        ClipboardCopyRejected(:final reason) =>
          'BLOCKED (${kind.name}) — reason: ${reason.name}',
      };
    });
  }

  Future<void> _testExport() async {
    const content = 'ducdang_platform sample export\nstatus=sandbox\n';
    final payload = MediaPayload(
      bytes: Uint8List.fromList(utf8.encode(content)),
      fileName: 'showcase-export.txt',
      mimeType: 'text/plain; charset=utf-8',
      textContent: content,
      canCopy: true,
    );
    setState(() {
      _exportOutput =
          'Prepared MediaPayload("${payload.fileName}", '
          '${payload.bytes.length} bytes, mime=${payload.mimeType}, canCopy=${payload.canCopy}).';
    });
  }

  @override
  Widget build(BuildContext context) {
    final policy = StoreCompliancePolicy(
      isWebPlatform: _isWebPlatform,
      billingMode: _billingMode,
    );
    final problem = ProblemDetails.fromJson(const <String, dynamic>{
      'title': 'Validation Failed',
      'status': 422,
      'errorCode': 'INVALID_TAX_CODE',
      'correlationId': 'corr-demo-422',
      'detail': 'MST must match 10 digits or 10-3 digits.',
    });
    const paged = PagedResult<String>(
      items: <String>['Item A', 'Item B', 'Item C'],
      totalCount: 12,
      pageSize: 3,
    );
    const sse = SseEvent(
      id: 'evt-42',
      event: 'order.updated',
      data: '{"status":"fulfilled"}',
    );
    const okResult = Result<int, String>.ok(200);
    const errResult = Result<int, String>.error('TIMEOUT');
    final marks = widget.services.startupTracker.marks;

    return CanonicalConstrainedFeed(
      maxWidth: 1080,
      children: [
        // 1. Config & StoreCompliancePolicy
        ShowcaseSection(
          title: 'EnvironmentConfig, ServiceEndpointsConfig & StoreCompliancePolicy',
          subtitle: 'Rejects forbidden server-secret keys and cleartext HTTP in release mode.',
          barrelTag: 'core.dart',
          child: Column(
            crossAxisAlignment: CrossAxisAlignment.start,
            children: [
              Wrap(
                spacing: PlatformSpacing.sm,
                runSpacing: PlatformSpacing.sm,
                children: [
                  PlatformButton(
                    label: 'Validate Valid Config',
                    onPressed: () => _validateConfig(injectSecret: false),
                  ),
                  PlatformButton(
                    label: 'Test Forbidden Secret',
                    variant: PlatformButtonVariant.danger,
                    onPressed: () => _validateConfig(injectSecret: true),
                  ),
                ],
              ),
              const SizedBox(height: PlatformSpacing.sm),
              ShowcaseKeyValue(
                label: 'Validation Result',
                value: _configCheckResult,
                monospace: true,
              ),
              const Divider(height: PlatformSpacing.xl),
              Wrap(
                spacing: PlatformSpacing.md,
                runSpacing: PlatformSpacing.sm,
                crossAxisAlignment: WrapCrossAlignment.center,
                children: [
                  FilterChip(
                    label: Text(
                      _isWebPlatform ? 'Platform: Web' : 'Platform: Mobile',
                    ),
                    selected: _isWebPlatform,
                    onSelected: (v) => setState(() => _isWebPlatform = v),
                  ),
                  ChoiceChip(
                    label: const Text('WEB_CHECKOUT'),
                    selected:
                        _billingMode == StoreCompliancePolicy.webCheckoutMode,
                    onSelected: (_) => setState(
                      () =>
                          _billingMode = StoreCompliancePolicy.webCheckoutMode,
                    ),
                  ),
                  ChoiceChip(
                    label: const Text('COMPANION_SYNC_ONLY'),
                    selected:
                        _billingMode ==
                        StoreCompliancePolicy.companionSyncOnlyMode,
                    onSelected: (_) => setState(
                      () => _billingMode =
                          StoreCompliancePolicy.companionSyncOnlyMode,
                    ),
                  ),
                ],
              ),
              const SizedBox(height: PlatformSpacing.sm),
              ShowcaseKeyValue(
                label: 'Commercial UI',
                value: '${policy.allowCommercialCheckoutUi}',
                monospace: true,
              ),
              ShowcaseKeyValue(
                label: 'Currency Symbols',
                value: '${policy.allowCurrencySymbols}',
                monospace: true,
              ),
              ShowcaseKeyValue(
                label: 'Store-safe Mobile',
                value: '${policy.isStoreSafeMobile}',
                monospace: true,
              ),
            ],
          ),
        ),
        const SizedBox(height: PlatformSpacing.lg),

        // 2. PII Sanitizer & Redirect Safety
        ShowcaseSection(
          title: 'PiiSanitizer & RedirectSafetyPolicy',
          subtitle: 'Live redaction and open-redirect defense testing.',
          barrelTag: 'core.dart',
          child: Column(
            crossAxisAlignment: CrossAxisAlignment.start,
            children: [
              PlatformTextField(
                label: 'Raw text to sanitize',
                controller: _piiController,
                onChanged: (v) => setState(
                  () => _sanitizedOutput = PiiSanitizer.sanitizeText(v),
                ),
              ),
              const SizedBox(height: PlatformSpacing.xs),
              ShowcaseKeyValue(
                label: 'Sanitized Output',
                value: _sanitizedOutput,
                monospace: true,
              ),
              const Divider(height: PlatformSpacing.xl),
              PlatformTextField(
                label: 'Redirect target (try https://evil.test or /login)',
                controller: _redirectController,
                onChanged: (v) => setState(() {
                  final safe = widget.services.redirectPolicy.sanitize(v);
                  _redirectOutput = safe != null
                      ? 'ALLOWED → $safe'
                      : 'REJECTED → fallback: ${widget.services.redirectPolicy.defaultDestination}';
                }),
              ),
              const SizedBox(height: PlatformSpacing.xs),
              ShowcaseKeyValue(
                label: 'Redirect Verdict',
                value: _redirectOutput,
                monospace: true,
              ),
            ],
          ),
        ),
        const SizedBox(height: PlatformSpacing.lg),

        // 3. Vault & Migration
        ShowcaseSection(
          title: 'InMemorySecureStorageVault & VaultKeyMigrationHelper',
          subtitle: 'Seed legacy v1 keys, migrate to v2, and wipe namespace.',
          barrelTag: 'core.dart',
          child: Column(
            crossAxisAlignment: CrossAxisAlignment.start,
            children: [
              Wrap(
                spacing: PlatformSpacing.sm,
                runSpacing: PlatformSpacing.sm,
                children: [
                  PlatformButton(
                    label: 'Seed v1 & Migrate → v2',
                    onPressed: _seedAndMigrateVault,
                  ),
                  PlatformButton(
                    label: 'Wipe "auth" Namespace',
                    variant: PlatformButtonVariant.danger,
                    onPressed: _wipeVault,
                  ),
                ],
              ),
              const SizedBox(height: PlatformSpacing.sm),
              ShowcaseKeyValue(label: 'Status', value: _vaultStatus),
              ShowcaseKeyValue(
                label: 'Active Keys',
                value: _vaultKeys.isEmpty ? '(none)' : _vaultKeys.join(', '),
                monospace: true,
              ),
            ],
          ),
        ),
        const SizedBox(height: PlatformSpacing.lg),

        // 4. Clipboard & MediaExport
        ShowcaseSection(
          title: 'PlatformClipboardService & MediaPayload',
          subtitle: 'Screens clipboard writes for JWT/Bearer/API keys and unmasked PII.',
          barrelTag: 'core.dart',
          child: Column(
            crossAxisAlignment: CrossAxisAlignment.start,
            children: [
              PlatformTextField(
                label: 'Clipboard candidate (try user@test.com or sk-live-1234567890abcdef)',
                controller: _clipboardController,
              ),
              const SizedBox(height: PlatformSpacing.sm),
              Wrap(
                spacing: PlatformSpacing.sm,
                runSpacing: PlatformSpacing.sm,
                children: [
                  PlatformButton(
                    label: 'Copy as OrderRef',
                    onPressed: () =>
                        _testClipboard(ClipboardContentKind.orderReference),
                  ),
                  PlatformButton(
                    label: 'Copy as CodeSnippet',
                    variant: PlatformButtonVariant.secondary,
                    onPressed: () =>
                        _testClipboard(ClipboardContentKind.codeSnippet),
                  ),
                  PlatformButton(
                    label: 'Build MediaPayload',
                    variant: PlatformButtonVariant.text,
                    onPressed: _testExport,
                  ),
                ],
              ),
              const SizedBox(height: PlatformSpacing.sm),
              ShowcaseKeyValue(label: 'Clipboard', value: _clipboardOutput),
              ShowcaseKeyValue(label: 'MediaPayload', value: _exportOutput),
            ],
          ),
        ),
        const SizedBox(height: PlatformSpacing.lg),

        // 5. Network Contracts & Utils
        ShowcaseSection(
          title: 'Network Contracts, TraceContext, Idempotency & Result',
          subtitle:
              'ProblemDetails, PagedResult, SseEvent, TraceContextGenerator, '
              'IdempotencyKey, Debouncer, Result, StartupPerformanceTracker.',
          barrelTag: 'core.dart',
          child: Column(
            crossAxisAlignment: CrossAxisAlignment.start,
            children: [
              ShowcaseKeyValue(
                label: 'ProblemDetails',
                value:
                    '${problem.status} ${problem.errorCode}: ${problem.detail}',
                monospace: true,
              ),
              ShowcaseKeyValue(
                label: 'PagedResult',
                value:
                    'page=${paged.page}, items=${paged.items.length}/${paged.totalCount}, hasMore=${paged.hasMore}',
                monospace: true,
              ),
              ShowcaseKeyValue(
                label: 'SseEvent',
                value: 'id=${sse.id}, event=${sse.event}, data=${sse.data}',
                monospace: true,
              ),
              ShowcaseKeyValue(
                label: 'IdempotencyKey',
                value: _idempotencyKey,
                monospace: true,
              ),
              ShowcaseKeyValue(
                label: 'traceparent',
                value: _trace.toTraceParent(),
                monospace: true,
              ),
              ShowcaseKeyValue(
                label: 'Result<int,String>',
                value:
                    'ok=${okResult.valueOrNull}, err=${errResult.errorOrNull}',
                monospace: true,
              ),
              ShowcaseKeyValue(
                label: 'RouteParamValidator',
                value:
                    '"order_123" → ${RouteParamValidator.validateSafeId("order_123")}, '
                    '"../etc" → ${RouteParamValidator.validateSafeId("../etc")}',
                monospace: true,
              ),
              ShowcaseKeyValue(
                label: 'Startup Marks',
                value: marks.entries
                    .map(
                      (e) =>
                          '${e.key}@${e.value.millisecondsSinceEpoch % 100000}',
                    )
                    .join(', '),
                monospace: true,
              ),
              const SizedBox(height: PlatformSpacing.sm),
              PlatformTextField(
                label: 'Debouncer input (300ms)',
                onChanged: (v) {
                  _debouncer.run(() {
                    if (!mounted) return;
                    setState(() {
                      _debounceCount++;
                      _debouncedText = '"$v" (emitted #$_debounceCount)';
                    });
                  });
                },
              ),
              ShowcaseKeyValue(
                label: 'Debounced Output',
                value: _debouncedText,
                monospace: true,
              ),
              const SizedBox(height: PlatformSpacing.sm),
              PlatformButton(
                label: 'Regenerate IDs',
                variant: PlatformButtonVariant.secondary,
                icon: Icons.refresh,
                onPressed: () => setState(() {
                  _idempotencyKey = IdempotencyKey.generate();
                  _trace = TraceContextGenerator.generate();
                }),
              ),
            ],
          ),
        ),
      ],
    );
  }
}
