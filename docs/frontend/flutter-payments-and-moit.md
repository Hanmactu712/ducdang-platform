# Core Flutter Payments, Mobile IAP & Vietnamese MoIT Compliance

> **Status**: Active · **Owner**: Platform / Billing & Compliance · **Last updated**: 2027-01-01 · **Related**: [ADR-061-01](/architecture/adrs/ADR-061-01-core-flutter-platform), [Core Architecture](/frontend/flutter-core-architecture)

## Exact Integer `Money` & Split Pricing Authority

- `Money` stores exact integer `minorUnits` + uppercase ISO-4217/settlement `scale` (`defaultCurrencyScales`: `VND: 0`, `USD: 2`, `USDT: 2`), parsed via `Money.parseDecimalString` with **zero `double` arithmetic**. Invalid formats, scientific notation, excess non-zero fractional digits, and `int64` overflow throw `FormatException`.
- **Store compliance gating (`StoreCompliancePolicy`)**: `allowCommercialCheckoutUi` and `allowCurrencySymbols` return `true` only when `isWebPlatform` is `true` and `billingMode == 'WEB_CHECKOUT'`. On mobile platforms (`isStoreSafeMobile == true`, e.g. `COMPANION_SYNC_ONLY`), commercial Web checkout UI and currency symbols are suppressed.
- **Web checkout**: Backend-returned quotes (`OrderQuote`) are authoritative for totals, discounts, VAT, and fees.
- **Mobile IAP**: Conditional `dart.library.io` export (`store_kit_play_iap_adapter.dart`) isolates `in_app_purchase` from Web builds. StoreKit / Google Play localized pricing is authoritative for UI display; backend receipt verification (`IapReceiptVerificationPort`) is strictly authoritative for entitlement granting.

## Web Gateways, Redirect Safety & B2B Invoice Capture

- **Built-in adapters** (`lib/src/payments/data/adapters/builtin_gateway_adapters.dart`):
  - `VnPayGatewayAdapter` (`providerId: 'VNPay'`, allow-list `*.vnpayment.vn`)
  - `SePayGatewayAdapter` (`providerId: 'SePay'`, allow-list `*.sepay.vn`, dual-mode returning `hostedRedirect` when `checkoutUrl` is present or `directQr` when `qrPayload` is present)
  - `StripeGatewayAdapter` (configurable `providerId`, default `'Stripe'`, allow-list `checkout.stripe.com`)
- **Redirect validation**: Hosted checkouts are validated by `GatewayRedirectValidator` (HTTPS, zero `userinfo`, allow-list matching where leading `*.` matches subdomains only) before launching externally.
- **Return-URL recovery (`OrderTrackingCubit` & `PaymentsRouteModule`)**: Registers `/payments/return` and `/payments/orders/:orderId` (path param validated via `RouteParamValidator.validateSafeId`). `recoverFromReturnUri` ignores tampered client query status flags (e.g. `?status=success`, `?vnp_ResponseCode=00`) and always re-queries authoritative `getOrderStatus`.
- **Generic B2B invoice capture (`B2bInvoiceFields`)**: Ships as a reusable checkout widget capturing optional `B2bInvoiceInfo` (`taxCode` / Vietnamese `MST`, `legalName`, `registeredAddress`). Host apps wire it to their backend e-invoicing endpoints as needed.
- **Sandbox adapters**: `SandboxPaymentRepository` (accepting injectable `ClockProvider`, defaulting to `defaultSystemClock`) and sandbox gateway/IAP adapters enable self-contained testing and demos without live credentials.

## 3-State Vietnamese MoIT Compliance (`ducdang_platform/compliance_vn.dart`)

`MoitComplianceMode` supports three explicit states validated by `MoitConfigValidator.validate`:

- `notRequired`: Skips MoIT footer and validation (e.g. internal admin portals).
- `pendingReview`: Requires all legal entity fields (`legalName`, `enterpriseCode`, `issuedDate`, `issuingAuthority`, `registeredAddress`, `hotline`, `supportEmail`, `copyrightHolder`) and all 7 disclosures; omits the official seal.
- `approved`: Additionally requires `moitVerificationUrl` on `https://online.gov.vn/...` (or subdomain) and renders the self-hosted `MoitBadgeButton`.

| Requirement | Desktop Web | Mobile Companion (`COMPANION_SYNC_ONLY`) |
| --- | --- | --- |
| Legal entity metadata (`LegalEntityProfile`, Decree 52/2013 & 85/2021) | Required in `pendingReview` & `approved` | Accessible in store-safe Legal Hub |
| Official MoIT seal (`MoitBadgeButton`) | Omitted in `pendingReview`; self-hosted `assets/images/moit_badge.png` (`package: 'ducdang_platform'`, CSP `img-src 'self'` safe) in `approved` | Statutory `online.gov.vn` link permitted when `approved` |
| Legal Hub & 7 public disclosures (`ComplianceRouteModule`: `/legal`, `/legal/terms`, `/legal/payment`, `/legal/delivery`, `/legal/refund`, `/legal/warranty-complaints`, `/legal/privacy`, `/legal/contact`) | Marked `isPublicLegalRoute: true`; bypass auth, 2FA, deletion, and inactivity guards | Store-safe payment/delivery copy via `BundledPolicyDocumentProvider(storeSafeMobile: true)` |
| Pre-payment review/edit, un-prechecked consent, receipt export | Enforced in `CheckoutCubit`, `TermsConsentCheckbox`, and `OrderReceiptView` | Hidden when `!StoreCompliancePolicy.allowCommercialCheckoutUi` |
| Sanitized Markdown disclosures (Decree 13/2023) | `RemoteCmsPolicyDocumentProvider.stripUnsafeHtml` strips `<script>`, `<iframe>`, and HTML tags before rendering with `flutter_markdown_plus` | Same sanitization with bundled fallback |
