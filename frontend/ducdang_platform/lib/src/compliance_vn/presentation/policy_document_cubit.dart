import '../../../core.dart';

import '../domain/moit_entities.dart';

/// Cubit managing loading, locale switching, and store-safe variants of a
/// Vietnamese MoIT disclosure document.
///
class PolicyDocumentCubit extends SafeCubit<AsyncViewState<PolicyDocument>> {
  /// Creates a [PolicyDocumentCubit].
  PolicyDocumentCubit({required PolicyDocumentProvider provider})
      : _provider = provider,
        super(const AsyncViewState<PolicyDocument>());

  final PolicyDocumentProvider _provider;

  /// Loads [type] for [localeCode] and [storeSafeMobile] flag.
  Future<void> load(
    DisclosureType type, {
    required String localeCode,
    bool storeSafeMobile = false,
  }) async {
    safeEmit(
      const AsyncViewState<PolicyDocument>(status: AsyncStatus.loading),
    );
    try {
      final doc = await _provider.loadDocument(
        type,
        localeCode: localeCode,
        storeSafeMobile: storeSafeMobile,
      );
      safeEmit(
        AsyncViewState<PolicyDocument>(
          status: AsyncStatus.success,
          data: doc,
        ),
      );
    } on Object catch (e) {
      safeEmit(
        AsyncViewState<PolicyDocument>(
          status: AsyncStatus.failure,
          errorCode: 'POLICY_LOAD_FAILED',
          errorMessage: e.toString(),
        ),
      );
    }
  }
}
