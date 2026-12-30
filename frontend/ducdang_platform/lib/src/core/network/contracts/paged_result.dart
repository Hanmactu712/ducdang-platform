import 'package:equatable/equatable.dart';
import 'package:meta/meta.dart';

/// Immutable paginated query response envelope.
///
@immutable
class PagedResult<T> extends Equatable {
  /// Creates a [PagedResult].
  const PagedResult({
    required this.items,
    required this.totalCount,
    this.page = 1,
    this.pageSize = 20,
    this.nextCursor,
  });

  /// Items contained in the current page.
  final List<T> items;

  /// Total items matching the query.
  final int totalCount;

  /// Current 1-based page number.
  final int page;

  /// Requested page size.
  final int pageSize;

  /// Optional opaque cursor for cursor-based pagination.
  final String? nextCursor;

  /// Whether additional pages remain.
  bool get hasMore => nextCursor != null
      ? nextCursor!.isNotEmpty
      : page * pageSize < totalCount;

  @override
  List<Object?> get props => [items, totalCount, page, pageSize, nextCursor];
}
