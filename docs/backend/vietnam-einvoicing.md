# Vietnam e-Invoicing & Accounting (`DucDang.Platform.Accounting.Vietnam`)

> **Status**: Active · **Owner**: Platform / Architecture · **Last updated**: 2026-12-20 · **Related**: [Platform Index](/overview/architecture), Flow: Vietnam e-Invoice Lifecycle, [Runbook: e-Invoice Outage](/operations/vietnam-einvoice-outage-and-review), `US-059-07`, `BR-059-07`, `FR-059-06`

`DucDang.Platform.Accounting.Vietnam` implements Vietnam Decree 123/2020 & 70/2025 electronic invoicing and VND accounting with **zero** `Marten` or `DucDang.Platform.Payments` dependency and **zero** persisted raw individual buyer PII (`Constitution VI.6`).

## Tax & Validation Rules

- **Enterprise `MST` vs Personal `CCCD`**: `CorporateTaxCodeValidator` enforces `^\d{10}(-\d{3})?$` for persisted corporate buyer records, rejecting 12-digit personal `CCCD` (`422 INVALID_CORPORATE_TAX_CODE`). Individual buyer details pass ephemerally in memory only during single-shot replacement calls.
- **0-Decimal VAT-Inclusive VND Math**: `VietnamTaxRules` splits VND gross amounts cleanly across `Zero (0)`, `Five (5)`, `Eight (8)`, `Ten (10)`, and `Kct (99)` (mapped to Viettel wire code `-2`).
- **Cutoff & FX**: `Asia/Ho_Chi_Minh` (`UTC+7`) tax date cutoff; `CachedBankTransferFxRateProvider` defaults `1 USDT = 1 USD` and falls back to last-known-good (LKG) rates with staleness alerts so checkout never stalls.
- **Live Annual Rollover**: `VietnamEInvoiceRuntimeConfigValidator` enables audited live updates of `TemplateCode`, `InvoiceSeries`, and `DefaultVatTier` propagated in `<= 5s` via `RuntimeOverrideInvalidatedIEv1`.

## Providers & Crash Recovery

- **`ViettelSInvoiceAdapter` (API v2)**: Bearer token auth (`POST /auth/login`), `createInvoice/{sellerTaxCode}` (`adjustType = "1"` replace, `"2"` downward adjustment), `searchInvoiceByTransactionUuid`, and HMAC-SHA256 webhook verification (`X-EInvoice-Signature`, `X-EInvoice-Timestamp`, `300s` replay window).
- **`SandboxVietnamEInvoiceAdapter`**: Deterministic dev/CI emulator supporting `replace:{orderId}` crash recovery and simulated `CQT` codes.
- **Manual Review Resolution**: `EInvoiceReviewResolutionAction` (`Requeue`, `MarkFailedPermanent`, `RecordExternalManualIssuance`).
