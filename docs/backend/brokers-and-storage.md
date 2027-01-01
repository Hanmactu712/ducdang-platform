# Brokers & Storage

> **Status**: Active · **Owner**: Platform / Architecture · **Last updated**: 2027-01-01 · **Related**: [Platform Index](/overview/architecture), [Runnable Samples](/samples/)

## Multi-Cloud Messaging (`DucDang.Platform.Messaging*`)

- **Canonical Envelope**: `CanonicalEnvelopeSerializer` enforces UTF-8 JSON payloads `<= 262,144` bytes (256 KiB) with `ReplicationChunkingHelper.MaxChunkPayloadBytes = 225_280` (220 KiB chunks).
- **Pluggable Topology**: Applications register `IPlatformTopologyCatalog` on `PlatformTopologyRegistry.Current` (see `backend/samples/Sample.Contracts/SampleContracts.cs` -> `SampleTopologyCatalog`); `DucDang.Platform.Messaging` carries zero dependency on app contract assemblies.
- **Supported Transports**:
  - `Local` (in-memory/per-service transport for zero-Docker runs and tests)
  - `RabbitMQ` (default broker in `backend/samples/docker-compose.yml` with ephemeral fanout broadcast)
  - `DucDang.Platform.Messaging.Gcp` (Google Cloud Pub/Sub + decoupled `GcpPubSubGooglePlayRtdnIngressBridge`)
  - `DucDang.Platform.Messaging.Aws` (SNS/SQS with `RawMessageDelivery = true`, Standard default + FIFO opt-in, redrive DLQ `<= 7d`)
- **Transactional Outbox & Projection Sync**: Wire `routes.UsePostgresqlEfCoreDurability()` inside `profile.UseWolverineMessaging(...)` whenever a PostgreSQL `ConnectionStrings:DefaultConnection` is configured. `WolverineStorageStartupCoordinator` verifies this at startup.
- **Encoding-Safe DLQ Erasure**: `PlatformDeadLetterPurger` uses `position(lower(@token) in lower(encode(body, 'escape'))) > 0` on PostgreSQL `wolverine_dead_letters` so raw non-UTF-8 poison bytes (`0xFF 0xFE`) paired with mixed-case Firebase UIDs erase cleanly with zero PostgreSQL `22021` error.

### Reference Snippets in `backend/samples/`

- Topology & events: `backend/samples/Sample.Contracts/SampleContracts.cs` (`SampleOrderCreatedIEv1`, `SampleOrderRefundedIEv1`, `SampleInvoiceIssuedIEv1`, `SampleRuntimeConfigInvalidatedIEv1`, `SampleTopologyCatalog`)
- Publisher & runtime invalidation wiring: `backend/samples/Sample.WriteHost/Messaging/SampleMessagingExtensions.cs` (`WolverineRuntimeConfigInvalidationDispatcher`)
- Read-side projection consumers: `backend/samples/Sample.ReadHost/Consumers/SampleProjectionConsumers.cs`
- Opt-in AWS SNS/SQS & GCP Pub/Sub snippets: `backend/samples/Sample.WriteHost/CloudAdapters/SampleCloudAdapterExtensions.cs`

## Pre-Cutover Broker Drain Checklist

Run this checklist **before** changing `Messaging:Transport:Provider` in any Staging or Production environment:

1. Pause producers or enter maintenance mode so no new integration events enter the outbox.
2. Confirm `SELECT count(*) FROM <schema>.wolverine_outgoing_envelopes;` equals `0` on every write service schema.
3. Confirm consumer queue depth and unacked message count equal `0` across all subscribed topics/subscriptions.
4. Inspect `SELECT count(*) FROM <schema>.wolverine_dead_letters;` and export/resolve/replay any pending DLQ items (verify `platform_messaging_dlq_messages == 0`).
5. Confirm `platform_messaging_replication_lag_ms` has drained to baseline for >= 5 minutes.
6. Switch `Messaging:Transport:Provider`, restart hosts via immutable digest rollout, and verify `/health/ready` green before resuming producer traffic.

## Single-Pass Pluggable Storage (`Local`, `S3`, `Firebase`)

- Unified path layout: `{namespace}/active/{key}` and `{namespace}/archive/{key}` (with crash-idempotent `AlreadyArchived` handling and byte-range streaming without full buffering).
- Configuration binds from `Storage` (`Provider`, `StorageRoot`, `Namespace`, `MaxFileSizeBytes`).
- Two-tier content signature validation (`ContentSignatureValidator`):
  - Binary magic bytes including `.jpeg` and OpenXML `.docx`/`.pptx`/`.xlsx` (`50 4B 03 04`).
  - UTF-8 + PE/ELF/Mach-O/archive executable rejection across `.txt`, `.md`, `.json`, `.jsonl`, `.csv`, `.html`.
  - Declared `FileWriteMetadata(ContentType, OriginalExtension)` enforcement and untyped `.dat` executable blocking.
- Reference upload and byte-range download (`EndpointRouteCategory.BinaryRangeStream`): `POST /api/v1/sample/files` and `GET /api/v1/sample/files/{**key}?offset=0&length=7` in `backend/samples/Sample.WriteHost/Endpoints/SampleWriteEndpoints.cs`.
- Opt-in `S3FileStorageBackend` and `FirebaseFileStorageBackend` switch snippets live in `backend/samples/Sample.WriteHost/CloudAdapters/SampleCloudAdapterExtensions.cs`.
