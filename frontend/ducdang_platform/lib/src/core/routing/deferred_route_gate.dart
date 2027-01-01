import 'package:flutter/widgets.dart';

/// Lightweight placeholder widget gate used when deferring feature route imports.
///
class DeferredRouteGate extends StatefulWidget {
  /// Creates a [DeferredRouteGate].
  const DeferredRouteGate({
    required this.loader,
    required this.builder,
    this.loadingBuilder,
    super.key,
  });

  /// Deferred library loader callback.
  final Future<void> Function() loader;

  /// Builds the loaded destination widget once [loader] completes.
  final WidgetBuilder builder;

  /// Optional loading fallback builder while deferred code loads.
  final WidgetBuilder? loadingBuilder;

  @override
  State<DeferredRouteGate> createState() => _DeferredRouteGateState();
}

class _DeferredRouteGateState extends State<DeferredRouteGate> {
  bool _loaded = false;

  @override
  void initState() {
    super.initState();
    widget
        .loader()
        .then((_) {
          if (mounted) {
            setState(() => _loaded = true);
          }
        })
        .catchError((Object _) {
          // Leave loading state intact on deferred load error; host handles retry/fallback.
        });
  }

  @override
  Widget build(BuildContext context) {
    if (_loaded) {
      return widget.builder(context);
    }
    return widget.loadingBuilder?.call(context) ?? const SizedBox.shrink();
  }
}
