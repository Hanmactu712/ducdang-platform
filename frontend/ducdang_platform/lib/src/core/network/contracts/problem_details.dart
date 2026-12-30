import 'package:equatable/equatable.dart';
import 'package:meta/meta.dart';

/// RFC 7807/9457 Problem Details error model returned by HTTP APIs.
///
@immutable
class ProblemDetails extends Equatable {
  /// Creates a [ProblemDetails] error descriptor.
  const ProblemDetails({
    required this.title,
    required this.status,
    this.type,
    this.detail,
    this.instance,
    this.errorCode,
    this.correlationId,
    this.errors,
  });

  /// Deserializes a [ProblemDetails] instance from a JSON map.
  factory ProblemDetails.fromJson(Map<String, dynamic> json) {
    Map<String, List<String>>? parsedErrors;
    if (json['errors'] is Map) {
      final rawErrors = json['errors'] as Map<dynamic, dynamic>;
      parsedErrors = rawErrors.map((key, value) {
        final list = value is List
            ? value.map((e) => e.toString()).toList(growable: false)
            : <String>[value.toString()];
        return MapEntry(key.toString(), list);
      });
    }

    final rawErrorCode = (json['errorCode'] as String?)?.trim();
    final rawCorr = (json['correlationId'] as String?)?.trim();
    return ProblemDetails(
      type: json['type'] as String?,
      title: json['title'] as String? ?? 'An error occurred',
      status: (json['status'] as num?)?.toInt() ?? 500,
      detail: json['detail'] as String?,
      instance: json['instance'] as String?,
      errorCode: (rawErrorCode != null && rawErrorCode.isNotEmpty)
          ? rawErrorCode
          : null,
      correlationId: (rawCorr != null && rawCorr.isNotEmpty) ? rawCorr : null,
      errors: parsedErrors,
    );
  }

  /// URI reference identifying the problem type.
  final String? type;

  /// Short human-readable summary of the problem type.
  final String title;

  /// HTTP status code.
  final int status;

  /// Human-readable explanation specific to this occurrence.
  final String? detail;

  /// URI reference identifying this occurrence.
  final String? instance;

  /// Machine-readable domain error code.
  final String? errorCode;

  /// Optional distributed correlation ID.
  final String? correlationId;

  /// Optional field-level validation errors.
  final Map<String, List<String>>? errors;

  /// Serializes to a JSON map.
  Map<String, dynamic> toJson() => <String, dynamic>{
        if (type != null) 'type': type,
        'title': title,
        'status': status,
        if (detail != null) 'detail': detail,
        if (instance != null) 'instance': instance,
        if (errorCode != null) 'errorCode': errorCode,
        if (correlationId != null) 'correlationId': correlationId,
        if (errors != null) 'errors': errors,
      };

  @override
  List<Object?> get props => [
        type,
        title,
        status,
        detail,
        instance,
        errorCode,
        correlationId,
        errors,
      ];
}
