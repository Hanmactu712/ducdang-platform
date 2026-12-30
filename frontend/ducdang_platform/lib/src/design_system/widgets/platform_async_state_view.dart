import 'package:flutter/material.dart';
import '../../../core.dart';

import 'platform_button.dart';

/// Renders loading, empty, localized error + retry, or success content from
/// an [AsyncViewState].
///
class PlatformAsyncStateView<T> extends StatelessWidget {
  /// Creates a [PlatformAsyncStateView].
  const PlatformAsyncStateView({
    required this.state,
    required this.builder,
    this.emptyTitle = 'Nothing here yet',
    this.errorTitle = 'Something went wrong',
    this.retryLabel = 'Retry',
    this.onRetry,
    super.key,
  });

  /// Current async view state.
  final AsyncViewState<T> state;

  /// Content builder invoked when [AsyncStatus.success] carries non-null data.
  final Widget Function(BuildContext context, T data) builder;

  /// Heading shown when [AsyncStatus.empty].
  final String emptyTitle;

  /// Heading shown when [AsyncStatus.failure].
  final String errorTitle;

  /// Label for the retry action button.
  final String retryLabel;

  /// Optional retry callback.
  final VoidCallback? onRetry;

  @override
  Widget build(BuildContext context) {
    return switch (state.status) {
      AsyncStatus.initial || AsyncStatus.loading => const Center(
          child: Padding(
            padding: EdgeInsets.all(24),
            child: CircularProgressIndicator(),
          ),
        ),
      AsyncStatus.empty => Center(
          child: Padding(
            padding: const EdgeInsets.all(24),
            child: Text(emptyTitle, textAlign: TextAlign.center),
          ),
        ),
      AsyncStatus.failure => Center(
          child: Padding(
            padding: const EdgeInsets.all(24),
            child: Column(
              mainAxisSize: MainAxisSize.min,
              children: [
                Text(
                  state.errorMessage ?? errorTitle,
                  textAlign: TextAlign.center,
                ),
                if (onRetry != null) ...[
                  const SizedBox(height: 12),
                  PlatformButton(label: retryLabel, onPressed: onRetry),
                ],
              ],
            ),
          ),
        ),
      AsyncStatus.success => state.data != null
          ? builder(context, state.data as T)
          : Center(child: Text(emptyTitle)),
    };
  }
}
