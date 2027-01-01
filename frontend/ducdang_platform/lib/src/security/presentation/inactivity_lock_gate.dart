import 'dart:async';

import 'package:flutter/foundation.dart' show kIsWeb;
import 'package:material_ui/material_ui.dart';

import '../../../components.dart';
import '../../../core.dart';
import '../domain/security_domain.dart';

/// App-level inactivity lock gate supporting mobile biometric/PIN resume locking,
/// configurable Web policy (`passThrough` vs `idleForceRelogin`), and public-route
/// bypass (`isBypassActive`, e.g. `/legal/*`).
///
class InactivityLockGate extends StatefulWidget {
  /// Creates an [InactivityLockGate].
  const InactivityLockGate({
    required this.isAuthenticated,
    required this.localAuth,
    required this.onForceRelogin,
    required this.child,
    this.inactivityThreshold = const Duration(minutes: 30),
    this.webPolicy = WebInactivityPolicy.passThrough,
    this.isBypassActive,
    this.clock = defaultSystemClock,
    this.isWebOverride,
    this.startupTracker,
    super.key,
  });

  /// Whether the user currently holds an authenticated session.
  final bool isAuthenticated;

  /// Biometric/PIN adapter used on mobile resume.
  final LocalAuthAdapter localAuth;

  /// Callback invoked when Web idle timeout triggers forced re-login.
  final VoidCallback onForceRelogin;

  /// Descendant application subtree.
  final Widget child;

  /// Idle/background threshold before lock or forced re-login triggers.
  final Duration inactivityThreshold;

  /// Web inactivity handling policy.
  final WebInactivityPolicy webPolicy;

  /// When returning `true` (e.g. `/legal/*`), suppresses lock & idle force-relogin.
  final bool Function()? isBypassActive;

  /// Injectable UTC clock for deterministic tests.
  final ClockProvider clock;

  /// Optional platform override for tests.
  final bool? isWebOverride;

  /// Optional startup performance tracker.
  final StartupPerformanceTracker? startupTracker;

  @override
  State<InactivityLockGate> createState() => _InactivityLockGateState();
}

class _InactivityLockGateState extends State<InactivityLockGate>
    with WidgetsBindingObserver {
  DateTime? _backgroundedAt;
  bool _locked = false;
  Timer? _webIdleTimer;

  bool get _isWeb => widget.isWebOverride ?? kIsWeb;

  bool get _bypassed => widget.isBypassActive?.call() ?? false;

  @override
  void initState() {
    super.initState();
    WidgetsBinding.instance.addObserver(this);
    _resetWebIdleTimer();
  }

  @override
  void didUpdateWidget(covariant InactivityLockGate oldWidget) {
    super.didUpdateWidget(oldWidget);
    if (oldWidget.isAuthenticated != widget.isAuthenticated ||
        oldWidget.webPolicy != widget.webPolicy) {
      _resetWebIdleTimer();
    }
  }

  @override
  void dispose() {
    _webIdleTimer?.cancel();
    WidgetsBinding.instance.removeObserver(this);
    super.dispose();
  }

  void _resetWebIdleTimer() {
    _webIdleTimer?.cancel();
    if (!_isWeb ||
        !widget.isAuthenticated ||
        widget.webPolicy != WebInactivityPolicy.idleForceRelogin) {
      return;
    }
    _webIdleTimer = Timer(widget.inactivityThreshold, () {
      if (!mounted || _bypassed || !widget.isAuthenticated) return;
      widget.onForceRelogin();
    });
  }

  @override
  void didChangeAppLifecycleState(AppLifecycleState state) {
    if (_isWeb || !widget.isAuthenticated) return;
    if (state == AppLifecycleState.paused) {
      _backgroundedAt = widget.clock();
      return;
    }
    if (state == AppLifecycleState.resumed) {
      final leftAt = _backgroundedAt;
      _backgroundedAt = null;
      if (leftAt == null || _bypassed) return;
      if (widget.clock().difference(leftAt) >= widget.inactivityThreshold) {
        setState(() => _locked = true);
      }
    }
  }

  Future<void> _unlock() async {
    final ok = await widget.localAuth.authenticate(
      localizedReason: 'Unlock to resume your session',
    );
    if (ok && mounted) {
      setState(() => _locked = false);
    }
  }

  @override
  Widget build(BuildContext context) {
    final showLockOverlay = _locked && widget.isAuthenticated && !_bypassed;
    final content = Stack(
      children: [
        widget.child,
        if (showLockOverlay)
          Positioned.fill(
            child: Material(
              color: Theme.of(context).colorScheme.surface,
              child: Center(
                child: Column(
                  mainAxisSize: MainAxisSize.min,
                  children: [
                    const Icon(Icons.lock_outline, size: 48),
                    const SizedBox(height: 16),
                    const Text('Session locked due to inactivity'),
                    const SizedBox(height: 16),
                    PlatformButton(
                      label: 'Unlock',
                      onPressed: _unlock,
                    ),
                  ],
                ),
              ),
            ),
          ),
      ],
    );

    if (_isWeb && widget.webPolicy == WebInactivityPolicy.idleForceRelogin) {
      return Listener(
        onPointerDown: (_) => _resetWebIdleTimer(),
        onPointerMove: (_) => _resetWebIdleTimer(),
        child: content,
      );
    }
    return content;
  }
}
