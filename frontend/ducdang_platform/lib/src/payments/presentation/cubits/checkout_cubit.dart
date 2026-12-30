import 'package:equatable/equatable.dart';
import '../../../../compliance_vn.dart';
import '../../../../core.dart';

import '../../domain/entities/payment_entities.dart';
import '../../domain/services/gateway_and_repository.dart';

/// Immutable state emitted by [CheckoutCubit].
///
class CheckoutState extends Equatable {
  /// Creates a [CheckoutState].
  const CheckoutState({
    this.status = PaymentOrderStatus.pendingReview,
    this.quote,
    this.order,
    this.instruction,
    this.termsAccepted = false,
    this.b2bInvoice,
    this.isSubmitting = false,
    this.requiresPermanentAccount = false,
    this.activeIdempotencyKey,
    this.failure,
  });

  /// Current checkout lifecycle status.
  final PaymentOrderStatus status;

  /// Active server-authoritative quote.
  final OrderQuote? quote;

  /// Created payment order, if submitted.
  final PaymentOrder? order;

  /// Validated gateway instruction produced after order creation.
  final PaymentInstruction? instruction;

  /// Explicit un-prechecked MoIT terms consent flag.
  final bool termsAccepted;

  /// Optional generic B2B invoice capture info.
  final B2bInvoiceInfo? b2bInvoice;

  /// Guards duplicate double-tap submissions.
  final bool isSubmitting;

  /// `true` when anonymous user must sign in/link before checkout.
  final bool requiresPermanentAccount;

  /// Active idempotency key retained across retries of the same draft.
  final String? activeIdempotencyKey;

  /// Most recent checkout failure, if any.
  final PaymentFailure? failure;

  /// Returns a copy with selectively updated fields.
  CheckoutState copyWith({
    PaymentOrderStatus? status,
    OrderQuote? quote,
    PaymentOrder? order,
    PaymentInstruction? instruction,
    bool? termsAccepted,
    B2bInvoiceInfo? b2bInvoice,
    bool? isSubmitting,
    bool? requiresPermanentAccount,
    String? activeIdempotencyKey,
    PaymentFailure? failure,
    bool clearFailure = false,
  }) =>
      CheckoutState(
        status: status ?? this.status,
        quote: quote ?? this.quote,
        order: order ?? this.order,
        instruction: instruction ?? this.instruction,
        termsAccepted: termsAccepted ?? this.termsAccepted,
        b2bInvoice: b2bInvoice ?? this.b2bInvoice,
        isSubmitting: isSubmitting ?? this.isSubmitting,
        requiresPermanentAccount:
            requiresPermanentAccount ?? this.requiresPermanentAccount,
        activeIdempotencyKey: activeIdempotencyKey ?? this.activeIdempotencyKey,
        failure: clearFailure ? null : (failure ?? this.failure),
      );

  @override
  List<Object?> get props => [
        status,
        quote,
        order,
        instruction,
        termsAccepted,
        b2bInvoice,
        isSubmitting,
        requiresPermanentAccount,
        activeIdempotencyKey,
        failure,
      ];
}

/// Cubit orchestrating MoIT-compliant multi-step checkout (permanent-account gate,
/// review/edit, un-prechecked consent, idempotent submit, gateway instruction handoff).
///
class CheckoutCubit extends SafeCubit<CheckoutState> {
  /// Creates a [CheckoutCubit].
  CheckoutCubit({
    required PaymentRepository repository,
    required PaymentGatewayRegistry registry,
    this.policy = const PaymentCheckoutPolicy(),
    ClockProvider clock = defaultSystemClock,
  })  : _repository = repository,
        _registry = registry,
        _clock = clock,
        super(const CheckoutState());

  final PaymentRepository _repository;
  final PaymentGatewayRegistry _registry;
  final ClockProvider _clock;

  /// Active checkout policy toggles.
  final PaymentCheckoutPolicy policy;

  /// Loads a server-authoritative quote for review.
  Future<void> prepareQuote({
    required String itemId,
    required int quantity,
    required String providerId,
    required String currencyCode,
  }) async {
    safeEmit(state.copyWith(isSubmitting: true, clearFailure: true));
    final result = await _repository.createQuote(
      itemId: itemId,
      quantity: quantity,
      providerId: providerId,
      currencyCode: currencyCode,
    );
    result.when(
      ok: (quote) => safeEmit(
        state.copyWith(
          isSubmitting: false,
          quote: quote,
          status: PaymentOrderStatus.pendingReview,
          termsAccepted: false,
          activeIdempotencyKey: IdempotencyKey.generate(),
        ),
      ),
      error: (failure) => safeEmit(
        state.copyWith(isSubmitting: false, failure: failure),
      ),
    );
  }

  /// Updates the explicit un-prechecked terms consent checkbox.
  void setTermsAccepted({required bool accepted}) =>
      safeEmit(state.copyWith(termsAccepted: accepted, clearFailure: true));

  /// Updates optional B2B invoice details.
  void setB2bInvoice(B2bInvoiceInfo? info) =>
      safeEmit(state.copyWith(b2bInvoice: info, clearFailure: true));

  /// Submits the reviewed order enforcing permanent-account gate, consent, B2B `MST`
  /// validation, and double-tap idempotency.
  Future<void> submitOrder({
    required bool isAnonymousUser,
    Map<DisclosureType, String> policyVersions =
        const <DisclosureType, String>{},
  }) async {
    if (state.isSubmitting) return;
    if (isAnonymousUser && !policy.allowGuestCheckout) {
      safeEmit(
        state.copyWith(
          requiresPermanentAccount: true,
          failure: const PaymentFailure(
            code: 'PERMANENT_ACCOUNT_REQUIRED',
            message: 'Sign in or link a permanent account before checkout.',
          ),
        ),
      );
      return;
    }
    final quote = state.quote;
    if (quote == null) {
      safeEmit(
        state.copyWith(
          failure: const PaymentFailure(
            code: 'QUOTE_REQUIRED',
            message: 'Please select an item and review the quote first.',
          ),
        ),
      );
      return;
    }
    if (!state.termsAccepted) {
      safeEmit(
        state.copyWith(
          failure: const PaymentFailure(
            code: 'CONSENT_REQUIRED',
            message:
                'Please accept the terms and policies before placing your order.',
          ),
        ),
      );
      return;
    }
    final invoice = state.b2bInvoice;
    if (invoice != null && !invoice.isValidTaxCode) {
      safeEmit(
        state.copyWith(
          failure: const PaymentFailure(
            code: 'INVALID_MST',
            message: 'Tax code (MST) must match 10 digits or 10-3 digits.',
          ),
        ),
      );
      return;
    }

    final idemKey = state.activeIdempotencyKey ?? IdempotencyKey.generate();
    safeEmit(
      state.copyWith(
        isSubmitting: true,
        requiresPermanentAccount: false,
        activeIdempotencyKey: idemKey,
        clearFailure: true,
      ),
    );

    final orderResult = await _repository.createOrder(
      quote: quote,
      idempotencyKey: idemKey,
      termsConsent: TermsConsentSnapshot(
        accepted: true,
        policyVersions: policyVersions,
        acceptedAtUtc: _clock(),
      ),
      b2bInvoice: policy.enableB2bInvoiceCapture ? invoice : null,
    );

    await orderResult.when(
      ok: (order) async {
        final adapter = _registry.find(order.providerId);
        var instruction = order.instruction;
        PaymentFailure? failure;
        if (adapter != null) {
          final initResult = await adapter.initiateCheckout(order);
          initResult.when(
            ok: (inst) => instruction = inst,
            error: (err) => failure = err,
          );
        }
        safeEmit(
          state.copyWith(
            isSubmitting: false,
            order: order,
            instruction: instruction,
            status: order.status,
            failure: failure,
          ),
        );
      },
      error: (err) async => safeEmit(
        state.copyWith(isSubmitting: false, failure: err),
      ),
    );
  }
}
