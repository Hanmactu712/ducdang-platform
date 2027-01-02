import 'package:ducdang_platform/ducdang_platform.dart';
import 'package:material_ui/material_ui.dart';

import '../showcase_services.dart';
import '../widgets/showcase_section.dart';

/// Showcases `observability_firebase.dart` and `core.dart` logging/monitoring sinks.
class ObservabilityPage extends StatefulWidget {
  /// Creates an [ObservabilityPage].
  const new({required this.services, super.key});

  /// Shared sandbox services.
  final ShowcaseServices services;

  @override
  State<ObservabilityPage> createState() => _ObservabilityPageState();
}

class _ObservabilityPageState extends State<ObservabilityPage> {
  int _counter = 1;

  Future<void> _emitInfo() async {
    widget.services.logger.info(
      'Demo log #$_counter for user jane.doe@example.com',
      attributes: <String, Object?>{'email': 'jane.doe@example.com'},
    );
    await widget.services.monitoring.recordEvent(
      'demo_event_$_counter',
      attributes: <String, Object?>{'phone': '0901234567'},
    );
    widget.services.monitoring.addBreadcrumb('user-action-$_counter');
    if (mounted) setState(() => _counter++);
  }

  Future<void> _emitError() async {
    await widget.services.monitoring.recordError(
      StateError(
        'Simulated error #$_counter with token Bearer eyJhbGciOiJIUzI1NiJ9',
      ),
      StackTrace.current,
      attributes: const <String, Object?>{'severity': 'demo'},
    );
    if (mounted) setState(() => _counter++);
  }

  @override
  Widget build(BuildContext context) {
    final semantic =
        Theme.of(context).extension<PlatformSemanticColors>() ??
        PlatformSemanticColors.light;
    final logs = widget.services.logSink.snapshot.reversed.take(15).toList();
    final events = widget.services.monitoringSink.events.reversed
        .take(10)
        .toList();
    final breadcrumbs = widget.services.monitoringSink.breadcrumbs.reversed
        .take(12)
        .toList();
    final errors = widget.services.monitoringSink.errors.reversed
        .take(10)
        .toList();

    return CanonicalConstrainedFeed(
      maxWidth: 1080,
      children: [
        ShowcaseSection(
          title: 'FirebaseCrashlyticsMonitoringSink & MonitoringFacade',
          subtitle:
              'Web-safe conditional export fanning sanitized events, errors, and '
              'breadcrumbs to Crashlytics + RingBufferMonitoringSink.',
          barrelTag: 'observability_firebase.dart',
          child: Column(
            crossAxisAlignment: CrossAxisAlignment.start,
            children: [
              ShowcaseKeyValue(
                label: 'Crashlytics Sink',
                value: widget.services.crashlyticsSink.runtimeType.toString(),
                monospace: true,
              ),
              ShowcaseKeyValue(
                label: 'User ID',
                value: widget.services.monitoringSink.userId ?? '(unset)',
                monospace: true,
              ),
              const SizedBox(height: PlatformSpacing.md),
              Wrap(
                spacing: PlatformSpacing.sm,
                runSpacing: PlatformSpacing.sm,
                children: [
                  PlatformButton(
                    label: 'Emit Info + PII Redaction',
                    icon: Icons.add_chart,
                    onPressed: _emitInfo,
                  ),
                  PlatformButton(
                    label: 'Emit Sanitized Error',
                    variant: PlatformButtonVariant.danger,
                    icon: Icons.bug_report_outlined,
                    onPressed: _emitError,
                  ),
                  PlatformButton(
                    label: 'Clear Log Ring Buffer',
                    variant: PlatformButtonVariant.secondary,
                    onPressed: () {
                      widget.services.logSink.clear();
                      setState(() {});
                    },
                  ),
                  PlatformButton(
                    label: 'Refresh',
                    variant: PlatformButtonVariant.text,
                    icon: Icons.refresh,
                    onPressed: () => setState(() {}),
                  ),
                ],
              ),
            ],
          ),
        ),
        const SizedBox(height: PlatformSpacing.lg),

        ShowcaseSection(
          title: 'Breadcrumbs (${breadcrumbs.length})',
          subtitle: 'Populated automatically by PlatformNavigationObserver and MonitoringFacade.',
          barrelTag: 'core.dart',
          child: Wrap(
            spacing: PlatformSpacing.xs,
            runSpacing: PlatformSpacing.xs,
            children: [
              for (final crumb in breadcrumbs)
                PlatformStatusBadge(label: crumb, color: semantic.info),
            ],
          ),
        ),
        const SizedBox(height: PlatformSpacing.lg),

        ShowcaseSection(
          title:
              'Monitoring Events (${events.length}) & Errors (${errors.length})',
          subtitle: 'Every string passes through PiiSanitizer before storage.',
          barrelTag: 'core.dart',
          child: Column(
            crossAxisAlignment: CrossAxisAlignment.start,
            children: [
              for (final evt in events)
                ShowcaseKeyValue(
                  label: evt.name,
                  value: '${evt.severity.name} ${evt.attributes}',
                  monospace: true,
                ),
              if (errors.isNotEmpty) const Divider(height: PlatformSpacing.lg),
              for (final err in errors)
                Padding(
                  padding: const EdgeInsets.only(bottom: PlatformSpacing.xs),
                  child: Text(
                    'ERROR: $err',
                    style: TextStyle(
                      color: semantic.danger,
                      fontFamily: PlatformFonts.mono,
                      fontSize: 12,
                    ),
                  ),
                ),
            ],
          ),
        ),
        const SizedBox(height: PlatformSpacing.lg),

        ShowcaseSection(
          title: 'RingBufferLogSink (${logs.length} recent)',
          subtitle: 'Structured logs emitted by PlatformLogger & PlatformBlocObserver.',
          barrelTag: 'core.dart',
          child: Column(
            crossAxisAlignment: CrossAxisAlignment.start,
            children: [
              for (final entry in logs)
                Padding(
                  padding: const EdgeInsets.symmetric(vertical: 2),
                  child: Text(
                    '[${entry.level.name.toUpperCase()}] ${entry.loggerName}: '
                    '${entry.message}',
                    style: const TextStyle(
                      fontFamily: PlatformFonts.mono,
                      fontSize: 11,
                    ),
                  ),
                ),
            ],
          ),
        ),
      ],
    );
  }
}
