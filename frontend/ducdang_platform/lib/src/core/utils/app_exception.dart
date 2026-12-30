import 'package:equatable/equatable.dart';

/// Base structured exception carrying an optional machine-readable error code
/// and correlation identifier.
///
class AppException extends Equatable implements Exception {
  /// Creates an [AppException].
  const AppException(
    this.message, {
    this.code,
    this.correlationId,
    this.statusCode,
  });

  /// Human-readable error message.
  final String message;

  /// Optional machine-readable error code.
  final String? code;

  /// Optional distributed correlation ID.
  final String? correlationId;

  /// Optional HTTP status code.
  final int? statusCode;

  @override
  String toString() =>
      'AppException(code: $code, status: $statusCode, message: $message)';

  @override
  List<Object?> get props => [message, code, correlationId, statusCode];
}
