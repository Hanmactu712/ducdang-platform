import 'package:equatable/equatable.dart';

/// Structured exception representing GraphQL transport or operation errors.
///
class PlatformGraphQlException extends Equatable implements Exception {
  /// Creates a [PlatformGraphQlException].
  const PlatformGraphQlException({
    required this.message,
    this.errorCode,
    this.correlationId,
    this.statusCode,
  });

  /// Human-readable error message.
  final String message;

  /// Optional machine-readable GraphQL/domain error code.
  final String? errorCode;

  /// Optional distributed correlation ID.
  final String? correlationId;

  /// Optional HTTP status code if available.
  final int? statusCode;

  @override
  String toString() =>
      'PlatformGraphQlException(code: $errorCode, correlationId: $correlationId, message: $message)';

  @override
  List<Object?> get props => [message, errorCode, correlationId, statusCode];
}
