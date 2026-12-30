import 'package:equatable/equatable.dart';
import 'package:meta/meta.dart';

/// Cached authentication token paired with its UTC expiration timestamp.
///
@immutable
class TokenMetadata extends Equatable {
  /// Creates a [TokenMetadata].
  const TokenMetadata({
    required this.token,
    required this.expirationTime,
  });

  /// Bearer JWT token string.
  final String token;

  /// UTC expiry time for proactive refresh scheduling.
  final DateTime expirationTime;

  @override
  List<Object?> get props => [token, expirationTime];
}
