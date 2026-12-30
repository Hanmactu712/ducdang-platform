import 'package:equatable/equatable.dart';

/// Functional result type representing either success ([Ok]) or failure ([Err]).
///
sealed class Result<T, E> extends Equatable {
  /// Base const constructor.
  const Result();

  /// Creates a successful [Result] containing [value].
  const factory Result.ok(T value) = Ok<T, E>;

  /// Creates a failure [Result] containing [error].
  const factory Result.error(E error) = Err<T, E>;

  /// Returns `true` if this is a success result.
  bool get isOk => this is Ok<T, E>;

  /// Returns `true` if this is an error result.
  bool get isError => this is Err<T, E>;

  /// Returns the success value or `null` if this is an error.
  T? get valueOrNull => switch (this) {
        Ok<T, E>(value: final v) => v,
        Err<T, E>() => null,
      };

  /// Returns the error value or `null` if this is a success.
  E? get errorOrNull => switch (this) {
        Ok<T, E>() => null,
        Err<T, E>(error: final e) => e,
      };

  /// Pattern-matches over success and failure branches.
  R when<R>({
    required R Function(T value) ok,
    required R Function(E error) error,
  }) =>
      switch (this) {
        Ok<T, E>(value: final v) => ok(v),
        Err<T, E>(error: final e) => error(e),
      };
}

/// Success branch of [Result].
///
class Ok<T, E> extends Result<T, E> {
  /// Creates an [Ok] result containing [value].
  const Ok(this.value);

  /// The success payload value.
  final T value;

  @override
  List<Object?> get props => [value];
}

/// Error branch of [Result].
///
class Err<T, E> extends Result<T, E> {
  /// Creates an [Err] result containing [error].
  const Err(this.error);

  /// The error payload.
  final E error;

  @override
  List<Object?> get props => [error];
}
