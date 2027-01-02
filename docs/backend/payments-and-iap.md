# Payments & Mobile IAP (`DucDang.Platform.Payments`)

> **Status**: Active · **Owner**: Platform / Architecture · **Last updated**: 2027-01-01 · **Related**: [Platform Index](/overview/architecture), [Runnable Samples](/samples/)

`DucDang.Platform.Payments` provides reusable, broker-neutral payment orchestration referencing **only** `DucDang.Platform.Primitives` and `DucDang.Platform.Hosting` (zero `Marten`, zero `Google.Cloud.PubSub.V1`).

## Core Engines & Adapters

- **Hold / Overdraft / Settle / Release**: `TwoPhaseHoldEngine`, `StripedAccountWriteGate` (per-account serialization), `WebhookInboxDeduplicator`, and `ReconciliationWorkerBase`.
- **Gateways**: `IPaymentGatewayAdapter` implementations (`SandboxPaymentAdapter`, `GenericCardMoRAdapter`, `GenericVietnamQrAdapter`, `GenericCryptoAdapter`) supporting exact `decimal` full and partial `InitiateRefundAsync`.
- **Turnkey Generic Ledger**: `GenericLedgerAccount`, `GenericPaymentOrder`, `GenericRefundRecord`, and `GenericLedgerService` with `readonly record struct` IDs (`GenericLedgerAccountId`, `GenericPaymentOrderId`, `GenericRefundId`).
- **Store-Agnostic Ports**: `IIapReceiptStore`, `IWebhookInboxStore`, and `IGenericLedgerStore` (in-memory defaults built in; EF Core order/ledger snapshots in `Sample.WriteHost/Persistence/SampleWriteDbContext.cs`).

## Mobile IAP (Opt-In)

- **Apple App Store**: `AppleRootCaJwsVerifier` validates signed JWS transactions & Server Notifications V2 against pinned Apple Root CA X.509 certificates (`bundleId` + environment check).
- **Google Play**: `GooglePlayRtdnVerifier` validates OIDC-JWT HTTPS push webhooks alongside broker-neutral `IGooglePlayRtdnPayloadIngress` (wired at host composition to `DucDang.Platform.Messaging.Gcp`'s `GcpPubSubGooglePlayRtdnIngressBridge` when Pub/Sub pull is used — see `Sample.WriteHost/CloudAdapters/SampleCloudAdapterExtensions.cs`).
- **Binding & Quarantine**: Immutable single-`UserId` binding per `OriginalTransactionId`/`PurchaseToken` via `IapReceiptBindingService`; cross-account replay yields `409 IAP_ACCOUNT_MISMATCH`; unmapped early notifications quarantine in `QuarantinedIapNotification`.

## Reference Endpoints in `Sample.WriteHost`

- DI registration: `backend/samples/Sample.WriteHost/Payments/SamplePaymentsExtensions.cs`
- `POST /api/v1/sample/orders` — creates order with `IdempotencyMode.RequiredTwoPhase`
- `POST /api/v1/sample/orders/{orderId}/refunds` — exact `decimal` full/partial refund via `GenericPaymentOrder` + `SandboxPaymentAdapter`
- `POST /api/v1/sample/ledger/accounts`, `POST /api/v1/sample/ledger/holds`, `POST /api/v1/sample/ledger/holds/{holdId}/settle` — two-phase holds guarded by `StripedAccountWriteGate`
- `POST /api/v1/sample/webhooks/payments` — exactly-once inbox dedup via `WebhookInboxDeduplicator`
- `POST /api/v1/sample/iap/bind` — single-user immutable receipt binding (`409 IAP_ACCOUNT_MISMATCH` on cross-account replay)
