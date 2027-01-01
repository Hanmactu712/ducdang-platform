import 'dart:async';

import 'package:material_ui/material_ui.dart';

import '../domain/security_domain.dart';

/// Lifecycle-aware gate activating [ScreenProtectionService] while mounted and
/// optionally rendering a privacy overlay when screen capture is active.
///
class ScreenProtectionGate extends StatefulWidget {
  /// Creates a [ScreenProtectionGate].
  const ScreenProtectionGate({
    required this.service,
    required this.child,
    this.enabled = true,
    super.key,
  });

  /// Screen protection implementation.
  final ScreenProtectionService service;

  /// Protected subtree.
  final Widget child;

  /// Whether native screenshot protection is enabled.
  final bool enabled;

  @override
  State<ScreenProtectionGate> createState() => _ScreenProtectionGateState();
}

class _ScreenProtectionGateState extends State<ScreenProtectionGate> {
  StreamSubscription<bool>? _sub;
  bool _captured = false;

  @override
  void initState() {
    super.initState();
    unawaited(widget.service.setProtected(enabled: widget.enabled));
    _sub = widget.service.captureStateChanges.listen((capturing) {
      if (mounted) setState(() => _captured = capturing);
    });
  }

  @override
  void dispose() {
    unawaited(_sub?.cancel());
    unawaited(widget.service.setProtected(enabled: false));
    super.dispose();
  }

  @override
  Widget build(BuildContext context) {
    if (!_captured) return widget.child;
    return Stack(
      children: [
        widget.child,
        Positioned.fill(
          child: ColoredBox(
            color: Theme.of(context).colorScheme.surface,
            child: const Center(
              child: Text('Screen hidden during recording'),
            ),
          ),
        ),
      ],
    );
  }
}
