# Brokers & Storage

> **Status**: Active · **Owner**: Platform / Architecture · **Last updated**: 2026-12-20 · **Related**: [Platform Index](/overview/architecture), `US-059-03`, `US-059-05`, `FR-059-13`, `FR-059-14`, `NFR-059-04`

## Multi-Cloud Messaging (`DucDang.Platform.Messaging*`)

- **Canonical Envelope**: `CanonicalEnvelopeSerializer` enforces UTF-8 JSON payloads `<= 262,144` bytes (256 KiB) with `ReplicationChunkingHelper.MaxChunkPayloadBytes = 225_280` (220 KiB chunks).
- **Pluggable Topology**: Applications register `IPlatformTopologyCatalog` on `PlatformTopologyRegistry.Current`; `DucDang.Platform.Messaging` carries zero dependency on `App.Contracts`.
- **Supported Transports**:
  - `Local` (in-memory/PostgreSQL durability for zero-broker tests)
  - `RabbitMQ` (default on-prem/Docker Compose broker with ephemeral fanout broadcast)
  - `DucDang.Platform.Messaging.Gcp` (Google Cloud Pub/Sub + decoupled `GcpPubSubGooglePlayRtdnIngressBridge`)
  - `DucDang.Platform.Messaging.Aws` (SNS/SQS with `RawMessageDelivery = true`, Standard default + FIFO opt-in, redrive DLQ `<= 7d`)
- **Encoding-Safe DLQ Erasure**: `PlatformDeadLetterPurger` uses `position(lower(@token) in lower(encode(body, 'escape'))) > 0` on PostgreSQL `wolverine_dead_letters` so raw non-UTF-8 poison bytes (`0xFF 0xFE`) paired with mixed-case Firebase UIDs erase cleanly with zero PostgreSQL `22021` error.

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
- Two-tier content signature validation (`ContentSignatureValidator`):
  - Binary magic bytes including `.jpeg` and OpenXML `.docx`/`.pptx`/`.xlsx` (`50 4B 03 04`).
  - UTF-8 + PE/ELF/Mach-O/archive executable rejection across `.txt`, `.md`, `.json`, `.jsonl`, `.csv`, `.html`.
  - Declared `FileWriteMetadata(ContentType, OriginalExtension)` enforcement and untyped `.dat` executable blocking.
