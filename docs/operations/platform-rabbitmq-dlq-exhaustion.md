# Runbook: Messaging Dead-Letter Queue Growth and Envelope Validation Exhaustion

> **Status**: Active · **Owner**: Platform / SRE · **Last updated**: 2026-12-20 · **Related**: `docs/adr/ADR-055-01-event-driven-broker-agnostic-microservices.md`, `docs/adr/ADR-057-01-merge-workspace-into-inference.md`, `docs/adr/ADR-058-01-dedicated-read-service.md`, `FR-055-12`, `FR-055-13`, `NFR-055-05`, `NFR-058-06`

## Alert / Symptom

Alert `EventConsumerDlqStalled` (`platform_messaging_dlq_messages > 0`) or log warnings from `KernelIncomingEnvelopeValidator` / `EnvelopeRetentionCleanupWorker` indicate:

- Messages dead-lettered immediately with zero retries due to `OversizedEnvelopeException` (`> 262144` bytes), `UnknownEnvelopeException`, `InvalidIntegrationEventMetadataException` (missing/spoofed `x-platform-source-service` or missing `x-platform-partition-key` / required metadata), or `JsonException`.
- Transient failures (`DbUpdateConcurrencyException`, `EventStreamUnexpectedMaxEventIdException`, PostgreSQL serialization/deadlock `40001`/`40P01`) exhausted Wolverine's configured cooldown/scheduled retries and moved to the service `_error` queue / `wolverine_dead_letters`.
- Outbox/inbox `wolverine_outgoing_envelopes` / `wolverine_incoming_envelopes` retention cleanup lag.

## Impact

- Eventual-consistency integration events (`identity.lifecycle`, `identity.referrals`, `inference.billing`, `inference.activity`, `ledger.billing`, `ledger.hold-confirmations`, `ledger.affiliate`, `ledger.eligibility`, `read.control`, and the 4 ACL-isolated `*.read-sync` streams feeding `platform-read`) stall for the affected durable `{serviceName}-{topicName}` queue without crashing healthy HTTP endpoints. Also covers `ReadDlqNonEmpty` (`platform_read_dlq_depth > 0`).

## Dashboards & Queries

- Metrics: `platform_messaging_dlq_messages{service, topic}`, `platform_messaging_replication_lag_ms{consumer_service, event_type}`
- Logs: `CorrelationId = "<corr-id>"` and `SourceContext LIKE "Platform.Messaging.Wolverine%"`
- Broker inspection (RabbitMQ): `rabbitmqctl list_queues -p $RABBITMQ_VHOST name messages consumers` looking for `*_error` queues paired with `<service>-<topic>`

## Diagnosis

1. Inspect DLQ envelope headers (`exception-type`, `exception-message`, `x-platform-source-service`, `x-platform-partition-key`, `correlation-id`, `message-type`).
2. Classify the root cause:
   - `UnknownEnvelopeException` or `InvalidIntegrationEventMetadataException`: producer schema mismatch, ACL/publisher spoofing (`x-platform-source-service`), missing `IdentitySyncVersion`/`TurnSequence`, or uncataloged event not registered in `PlatformTopologyCatalog`.
   - `OversizedEnvelopeException`: payload exceeded `KernelMessaging:MaxEnvelopeBytes` (`262144` bytes).
   - `PostgresException` / `DbUpdateConcurrencyException`: prolonged database outage exceeding retry window.
3. Verify consumer `/health/ready` (`message-broker` and service database checks) across all active replicas.

## Mitigation

1. Restore downstream database/broker availability first, then replay `_error` queue / `<schema>.wolverine_dead_letters` envelopes back to their durable queue (broker shovel or `replayable = true`); all Feature `055` consumers are idempotent and monotonic.
2. For oversized or contract-invalid poison messages, inspect and remediate the producer release rather than blindly replaying.

## Escalation

Page **Platform On-Call** if `EventConsumerDlqStalled` alerts fire across multiple services simultaneously or broker readiness degrades.
