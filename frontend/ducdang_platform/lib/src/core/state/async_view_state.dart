import 'package:equatable/equatable.dart';

/// Canonical async status lifecycle for view states.
///
enum AsyncStatus {
  /// No request has been initiated yet.
  initial,

  /// A request is currently in flight.
  loading,

  /// The request succeeded with zero records.
  empty,

  /// The request succeeded with data.
  success,

  /// The request failed.
  failure,
}

/// Generic immutable async view state supporting all 5 canonical statuses.
///
class AsyncViewState<T> extends Equatable {
  /// Creates an [AsyncViewState].
  const AsyncViewState({
    this.status = AsyncStatus.initial,
    this.data,
    this.errorCode,
    this.errorMessage,
  });

  /// Current lifecycle status.
  final AsyncStatus status;

  /// Loaded payload when available.
  final T? data;

  /// Optional machine-readable error code.
  final String? errorCode;

  /// Optional localized/fallback error message.
  final String? errorMessage;

  /// Returns a copy with selectively updated fields.
  AsyncViewState<T> copyWith({
    AsyncStatus? status,
    T? data,
    String? errorCode,
    String? errorMessage,
    bool clearError = false,
  }) =>
      AsyncViewState<T>(
        status: status ?? this.status,
        data: data ?? this.data,
        errorCode: clearError ? null : (errorCode ?? this.errorCode),
        errorMessage: clearError ? null : (errorMessage ?? this.errorMessage),
      );

  @override
  List<Object?> get props => [status, data, errorCode, errorMessage];
}
