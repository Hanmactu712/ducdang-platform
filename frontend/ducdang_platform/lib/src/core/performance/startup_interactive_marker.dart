import 'package:flutter/widgets.dart';

import 'startup_performance_tracker.dart';

/// Marks the first interactive frame of its child into [tracker].
///
class StartupInteractiveMarker extends StatefulWidget {
  /// Creates a [StartupInteractiveMarker].
  const StartupInteractiveMarker({
    required this.tracker,
    required this.label,
    required this.child,
    super.key,
  });

  /// Tracker receiving the post-frame timestamp.
  final StartupPerformanceTracker tracker;

  /// Milestone label recorded on first post-frame callback.
  final String label;

  /// Descendant subtree.
  final Widget child;

  @override
  State<StartupInteractiveMarker> createState() =>
      _StartupInteractiveMarkerState();
}

class _StartupInteractiveMarkerState extends State<StartupInteractiveMarker> {
  bool _marked = false;

  @override
  void initState() {
    super.initState();
    WidgetsBinding.instance.addPostFrameCallback((_) {
      if (!_marked && mounted) {
        _marked = true;
        widget.tracker.mark(widget.label);
      }
    });
  }

  @override
  Widget build(BuildContext context) => widget.child;
}
