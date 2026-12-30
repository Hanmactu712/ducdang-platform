import 'package:equatable/equatable.dart';
import 'package:meta/meta.dart';

/// Immutable Server-Sent Event parsed by SSE streams.
///
@immutable
class SseEvent extends Equatable {
  /// Creates an [SseEvent].
  const SseEvent({
    required this.data,
    this.event,
    this.id,
  });

  /// Event payload text (joined across `data:` lines).
  final String data;

  /// Optional SSE event name (`event:` field).
  final String? event;

  /// Optional SSE event identifier (`id:` field).
  final String? id;

  @override
  List<Object?> get props => [data, event, id];
}
