# Core Flutter Payments, Mobile IAP & Vietnamese MoIT Compliance

> **Status**: Active · **Owner**: Platform / Billing & Compliance · **Last updated**: 2026-12-27 · **Related**: ADR-043-01, [ADR-061-01](/architecture/adrs/ADR-061-01-core-flutter-platform), Contract: Payments & MoIT

## Exact Integer `Money` & Split Pricing Authority

- `Money` stores exact integer `minorUnits` + ISO-4217/settlement `scale` (`VND: 0`, `USD: 2`, `USDT: 2`) parsed via `Money.parseDecimalString` with **zero `double` arithmetic** (`Constitution B8`).
- **Web checkout**: Backend-returned quotes (`OrderQuote`) are authoritative for totals, discounts, VAT, and fees.
- **Mobile IAP**: StoreKit / Google Play `ProductDetails` localized pricing is authoritative for UI display; backend receipt verification (`IapReceiptVerificationPort`) is strictly authoritative for entitlement granting.

## Web Gateways & Redirect Safety

- Built-in adapters: `VnPayGatewayAdapter` (`*.vnpayment.vn`), `SePayGatewayAdapter` (`*.sepay.vn`, dual-mode hosted redirect or direct VietQR), and `StripeGatewayAdapter` (`checkout.stripe.com`, configurable `providerId` e.g. `StripeOrMoR`).
- Hosted checkouts launch exclusively via top-level redirect or new tab (never `<iframe>`) after `GatewayRedirectValidator` enforces `https://`, zero `userinfo`, and host allow-list matching (leading `*.` matches subdomains only).
- Return-URL recovery (`OrderTrackingCubit.recoverFromReturnUri` / `/payments/return`) ignores client query status flags and always re-queries authoritative `getOrderStatus`.

## 3-State Vietnamese MoIT Compliance Checklist

| Decree / Requirement | Desktop Web | Mobile Companion (`COMPANION_SYNC_ONLY`) |
| --- | --- | --- |
| Legal entity info (`legalName`, `MST`, issue date, authority, address, hotline, email, copyright) — Decree 52/2013 & 85/2021 | Required in `pendingReview` & `approved` | Accessible in store-safe Legal Hub |
| Official MoIT seal (`online.gov.vn`) | Omitted in `pendingReview`; self-hosted `img-src 'self'` badge in `approved` | Statutory `online.gov.vn` link permitted when `approved` |
| 7 public disclosure screens (`/legal/terms`, `/payment`, `/delivery`, `/refund`, `/warranty-complaints`, `/privacy`, `/contact`) | Publicly accessible (bypass auth/2FA/deletion/lock) | Store-safe payment/delivery copy (no 3rd-party gateway branding, fiat pricing, or Web purchase steering) |
| Pre-payment review/edit, un-prechecked consent, receipt export | Enforced in `CheckoutCubit` & `OrderReceiptView` (`receipt-<orderNumber>.txt`) | Hidden in `COMPANION_SYNC_ONLY` mode |
| Privacy & data protection disclosures (Decree 13/2023) | Published in `/legal/privacy` (sanitized Markdown only) | Published in `/legal/privacy` |

`ADR-059-01` corporate B2B VAT/e-invoice UI remains deferred to its separate follow-up PR before `2027-03-20`.
