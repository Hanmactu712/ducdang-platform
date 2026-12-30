# Payments & Mobile IAP (`DucDang.Platform.Payments`)

> **Status**: Active · **Owner**: Platform / Architecture · **Last updated**: 2026-12-20 · **Related**: [Platform Index](/overview/architecture), Business: Billing, `US-059-06`, `BR-059-06`, `FR-059-05`

`DucDang.Platform.Payments` provides reusable, broker-neutral payment orchestration referencing **only** `DucDang.Platform.Primitives` and `DucDang.Platform.Hosting` (zero `Marten`, zero `Google.Cloud.PubSub.V1`).

## Core Engines & Adapters

- **Hold / Overdraft / Settle / Release**: `TwoPhaseHoldEngine`, `StripedAccountWriteGate` (per-account serialization), `WebhookInboxDeduplicator`, and `ReconciliationWorkerBase`.
- **Gateways**: `IPaymentGatewayAdapter` implementations (`SandboxPaymentAdapter`, `GenericCardMoRAdapter`, `GenericVietnamQrAdapter`, `GenericCryptoAdapter`) supporting exact `decimal` full and partial `InitiateRefundAsync`.
- **Turnkey Generic Ledger**: `GenericLedgerAccount`, `GenericPaymentOrder`, `GenericRefundRecord`, and `GenericLedgerService` with `readonly record struct` IDs (`GenericLedgerAccountId`, `GenericPaymentOrderId`, `GenericRefundId`).
- **Store-Agnostic Ports**: `IIapReceiptStore`, `IWebhookInboxStore`, and `IGenericLedgerStore` (in-memory defaults built in; EF Core in `Sample.WriteHost`, Marten in `ledger`).

## Mobile IAP (Opt-In)

- **Apple App Store**: `AppleRootCaJwsVerifier` validates signed JWS transactions & Server Notifications V2 against pinned Apple Root CA X.509 certificates (`bundleId` + environment check).
- **Google Play**: `GooglePlayRtdnVerifier` validates OIDC-JWT HTTPS push webhooks alongside broker-neutral `IGooglePlayRtdnPayloadIngress` (wired at host composition to `DucDang.Platform.Messaging.Gcp`'s `GcpPubSubGooglePlayRtdnIngressBridge` when Pub/Sub pull is used).
- **Binding & Quarantine**: Immutable single-`UserId` binding per `OriginalTransactionId`/`PurchaseToken`; cross-account replay yields `409 IAP_ACCOUNT_MISMATCH`; unmapped early notifications quarantine in `QuarantinedIapNotification`.
- **DucDang Platform Policy**: Live `ledger` and frozen `apps/` remain `COMPANION_SYNC_ONLY` by default (`BR-043-01`).
