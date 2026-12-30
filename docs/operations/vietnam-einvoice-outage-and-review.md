# Runbook: Vietnam e-Invoice Outage & Manual Review Resolution

> **Status**: Active · **Owner**: Platform / SRE · **Last updated**: 2026-12-20 · **Related**: [Vietnam e-Invoicing](/backend/vietnam-einvoicing), Alert Rules, `FR-059-06`

## Symptoms

- Alert `VietnamEInvoiceReviewBacklog` firing or elevated `409 EINVOICE_ISSUANCE_IN_PROGRESS` / `RejectedNeedsReview` records on `ledger`.
- `ViettelSInvoiceAdapter` returning HTTP 5xx, auth token refresh failures, or delayed `Mã cơ quan thuế` (`CQT`) responses.

## Triage Steps

1. Query `adminEInvoices` on `/graphql/admin` filtered by `status = RejectedNeedsReview` or `PendingAuthorityCode`.
2. Check provider outage status and confirm `ViettelSInvoiceAdapter` bearer-token auth (`/auth/login`) and callback HMAC secret health.
3. Verify FX fallback metrics if cross-currency orders are affected (checkout remains live via LKG rates).
4. Once the provider recovers, do **not** bypass deterministic `transactionUuid` (`orig:{orderId}` / `replace:{orderId}`).

## Remediation

- **Transient outage recovered**: Call `POST /api/v1/admin/einvoices/{orderId}/retry` with `Idempotency-Key` and mandatory `Reason`.
- **Irrecoverable rejection requiring manual portal issuance**: Issue manually in the provider portal, then call `POST /api/v1/admin/einvoices/{orderId}/resolve-review` with `Action = RecordExternalManualIssuance`, `ExternalInvoiceNumber`, `ExternalTaxAuthorityCode`, `ExternalIssueDateUtc`, and mandatory `Reason`.
- **Permanent non-issuable case**: Resolve with `Action = MarkFailedPermanent` and mandatory `Reason`. Every admin action records an immutable `AdminAuditEntry`.
