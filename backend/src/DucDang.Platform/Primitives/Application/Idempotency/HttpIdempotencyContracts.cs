namespace DucDang.Platform.Primitives.Application.Idempotency;

/// <summary>
/// Classifies an HTTP write endpoint's durable <c>Idempotency-Key</c> execution policy.
/// </summary>
/// <remarks>
/// Attach via endpoint metadata so <c>HttpIdempotencyMiddleware</c> selects the correct lifecycle mode (Constitution B8).
/// </remarks>
public enum IdempotencyMode
{
    /// <summary>Executes two-phase <c>Tx1</c>→<c>Tx2</c> deduplication when <c>Idempotency-Key</c> is supplied.</summary>
    OptionalTwoPhase = 0,

    /// <summary>Requires <c>Idempotency-Key</c>, rejecting missing headers with HTTP 400 <c>IDEMPOTENCY_KEY_REQUIRED</c>.</summary>
    RequiredTwoPhase = 1,

    /// <summary>Delegates deduplication and active-record reuse directly to the owning domain aggregate.</summary>
    DomainManaged = 2,

    /// <summary>Bypasses generic idempotency table caching (SSE streams, anonymous, webhooks, <c>410 Gone</c> stubs).</summary>
    Excluded = 3
}

/// <summary>
/// Lifecycle status of a persisted two-phase HTTP idempotency record.
/// </summary>
/// <remarks>
/// Persisted as <c>smallint</c> in relational and document stores.
/// </remarks>
public enum HttpIdempotencyStatus
{
    /// <summary>Pre-execution <c>Tx1</c> lease held while the request is executing.</summary>
    InProgress = 1,

    /// <summary>Completed <c>2xx</c> response snapshot committed atomically in <c>Tx2</c>.</summary>
    Completed = 2,

    /// <summary>Deterministic <c>4xx</c> domain rejection snapshot persisted without domain mutation.</summary>
    FailedDeterministic = 3
}

/// <summary>
/// Composite primary key uniquely scoping a durable HTTP <c>Idempotency-Key</c> record.
/// </summary>
/// <param name="ServiceName">Owning service identifier.</param>
/// <param name="ActorScope">Authenticated actor identifier (user ID or admin ID).</param>
/// <param name="RouteKey">Canonical <c>{HttpMethod} {RouteTemplate}</c> route key.</param>
/// <param name="IdempotencyKey">Bounded client-supplied <c>Idempotency-Key</c> header value.</param>
/// <remarks>
/// Part of the unified <c>DucDang.Platform</c> library.
/// </remarks>
public sealed record HttpIdempotencyRecordKey(
    string ServiceName,
    string ActorScope,
    string RouteKey,
    string IdempotencyKey);

/// <summary>
/// Store-agnostic persistence record for two-phase HTTP <c>Idempotency-Key</c> execution (<c>RPO = 0</c>).
/// </summary>
/// <remarks>
/// Exempt from <c>readonly record struct</c> ID wrappers under Constitution B2 for uniform EF Core and Marten mapping.
/// Never persist raw ephemeral individual buyer PII in <see cref="ResponseBodyJson"/> or <see cref="PreflightMarkerJson"/>.
/// </remarks>
public sealed class HttpIdempotencyRecord
{
    /// <summary>Owning service identifier (PK part 1).</summary>
    public string ServiceName { get; set; } = string.Empty;

    /// <summary>Authenticated actor identifier (PK part 2).</summary>
    public string ActorScope { get; set; } = string.Empty;

    /// <summary>Canonical HTTP method and route template key (PK part 3).</summary>
    public string RouteKey { get; set; } = string.Empty;

    /// <summary>Client-supplied idempotency key header value (PK part 4).</summary>
    public string IdempotencyKey { get; set; } = string.Empty;

    /// <summary>Keyed <c>HMAC-SHA256</c> request fingerprint derived from the service key ring.</summary>
    public string RequestFingerprintHmac { get; set; } = string.Empty;

    /// <summary>Key ring version identifier used to compute <see cref="RequestFingerprintHmac"/>.</summary>
    public string FingerprintKeyVersion { get; set; } = string.Empty;

    /// <summary>Current lifecycle state of the record.</summary>
    public HttpIdempotencyStatus Status { get; set; } = HttpIdempotencyStatus.InProgress;

    /// <summary>UTC expiration timestamp of the <c>Tx1</c> crash-recovery execution lease.</summary>
    public DateTimeOffset LeaseExpiresAtUtc { get; set; }

    /// <summary>Cached HTTP status code for <c>2xx</c> or deterministic <c>4xx</c> replays.</summary>
    public int? ResponseStatusCode { get; set; }

    /// <summary>Serialized JSON map of safe sync freshness headers echoed on replay.</summary>
    public string? ResponseSyncHeadersJson { get; set; }

    /// <summary>Canonical serialized JSON response body (zero raw ephemeral buyer PII).</summary>
    public string? ResponseBodyJson { get; set; }

    /// <summary>Optional Zero-PII pre-flight marker JSON (e.g. <c>replace:{orderId}</c> crash recovery).</summary>
    public string? PreflightMarkerJson { get; set; }

    /// <summary>Authenticated caller <see cref="Guid"/> indexed for <c>UserDeletedIEv2</c> erasure purge.</summary>
    public Guid? ActorUserId { get; set; }

    /// <summary>UTC creation timestamp.</summary>
    public DateTimeOffset CreatedAtUtc { get; set; }

    /// <summary>UTC retention expiration timestamp (default +24 hours).</summary>
    public DateTimeOffset ExpiresAtUtc { get; set; }
}

/// <summary>
/// Canonical response snapshot captured inside <c>Tx2</c> or deterministic <c>4xx</c> rejection.
/// </summary>
/// <param name="StatusCode">HTTP status code.</param>
/// <param name="SyncHeadersJson">Optional JSON map of safe sync headers.</param>
/// <param name="BodyJson">Canonical JSON response body.</param>
/// <remarks>
/// Part of the unified <c>DucDang.Platform</c> library.
/// </remarks>
public sealed record HttpIdempotencyResponseSnapshot(
    int StatusCode,
    string? SyncHeadersJson,
    string? BodyJson);

/// <summary>
/// Outcome of attempting to acquire a <c>Tx1</c> execution lease.
/// </summary>
/// <remarks>
/// Part of the unified <c>DucDang.Platform</c> library.
/// </remarks>
public enum IdempotencyLeaseOutcome
{
    /// <summary>Lease acquired; caller may execute the handler.</summary>
    Acquired = 1,

    /// <summary>Matching record already completed or failed deterministically; replay stored snapshot.</summary>
    Replay = 2,

    /// <summary>Active lease held by another concurrent execution; return HTTP 409.</summary>
    InProgressConflict = 3,

    /// <summary>Existing key has a different request fingerprint; return HTTP 422.</summary>
    PayloadMismatch = 4
}

/// <summary>
/// Result returned from <see cref="IHttpIdempotencyStore.TryAcquireLeaseAsync"/>.
/// </summary>
/// <param name="Outcome">Acquisition classification.</param>
/// <param name="ExistingRecord">Existing record when <paramref name="Outcome"/> is not <see cref="IdempotencyLeaseOutcome.Acquired"/>.</param>
/// <remarks>
/// Part of the unified <c>DucDang.Platform</c> library.
/// </remarks>
public sealed record IdempotencyLeaseResult(
    IdempotencyLeaseOutcome Outcome,
    HttpIdempotencyRecord? ExistingRecord = null);

/// <summary>
/// Store-agnostic persistence port for two-phase HTTP idempotency records across EF Core and Marten services.
/// </summary>
/// <remarks>
/// Concurrency: <see cref="TryAcquireLeaseAsync"/> must be atomic via primary-key uniqueness in an isolated <c>Tx1</c>.
/// <see cref="StageFinalizationInCurrentTransactionAsync"/> joins the active <c>Tx2</c> outbox/domain transaction when supported.
/// </remarks>
public interface IHttpIdempotencyStore
{
    /// <summary>Atomically acquires a <c>Tx1</c> execution lease or returns the matching replay/conflict outcome.</summary>
    /// <param name="record">Candidate <c>InProgress</c> lease record.</param>
    /// <param name="utcNow">Current UTC timestamp from injected <see cref="TimeProvider"/>.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>Lease acquisition outcome.</returns>
    Task<IdempotencyLeaseResult> TryAcquireLeaseAsync(
        HttpIdempotencyRecord record,
        DateTimeOffset utcNow,
        CancellationToken ct = default);

    /// <summary>Persists a Zero-PII pre-flight marker onto an active <c>InProgress</c> lease record.</summary>
    /// <param name="key">Composite record key.</param>
    /// <param name="preflightMarkerJson">Zero-PII JSON marker.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>Task completing once stored.</returns>
    Task UpdatePreflightMarkerAsync(
        HttpIdempotencyRecordKey key,
        string preflightMarkerJson,
        CancellationToken ct = default);

    /// <summary>Finalizes the response snapshot within the caller's active unit-of-work transaction (<c>Tx2</c>).</summary>
    /// <param name="key">Composite record key.</param>
    /// <param name="status">Terminal status (<see cref="HttpIdempotencyStatus.Completed"/> or <see cref="HttpIdempotencyStatus.FailedDeterministic"/>).</param>
    /// <param name="snapshot">Canonical response snapshot.</param>
    /// <param name="expiresAtUtc">Retention expiry timestamp.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>Task completing once staged or committed.</returns>
    Task StageFinalizationInCurrentTransactionAsync(
        HttpIdempotencyRecordKey key,
        HttpIdempotencyStatus status,
        HttpIdempotencyResponseSnapshot snapshot,
        DateTimeOffset expiresAtUtc,
        CancellationToken ct = default);

    /// <summary>Deletes an active <c>InProgress</c> lease after a transient <c>5xx</c> or unhandled fault.</summary>
    /// <param name="key">Composite record key.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>Task completing once released.</returns>
    Task ReleaseLeaseAsync(HttpIdempotencyRecordKey key, CancellationToken ct = default);

    /// <summary>Deletes expired idempotency records whose <c>ExpiresAtUtc</c> is at or before <paramref name="utcNow"/>.</summary>
    /// <param name="utcNow">Current UTC timestamp.</param>
    /// <param name="batchSize">Maximum rows to remove in one batch.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>Number of purged records.</returns>
    Task<int> PurgeExpiredAsync(DateTimeOffset utcNow, int batchSize = 500, CancellationToken ct = default);

    /// <summary>Purges all idempotency records owned by <paramref name="userId"/> on permanent account erasure.</summary>
    /// <param name="userId">Erased user's identifier.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>Number of deleted records.</returns>
    Task<int> PurgeByUserAsync(Guid userId, CancellationToken ct = default);
}

/// <summary>
/// Per-request scoped bridge carrying the active <c>Tx1</c> lease key and canonical response-snapshot formatter
/// between <c>DucDang.Platform.Hosting</c> middleware and <c>DucDang.Platform.Messaging</c> <c>Tx2</c> transaction middleware.
/// </summary>
/// <remarks>
/// Lifetime: register strictly as Scoped; never capture in singletons (Constitution B1).
/// </remarks>
public interface IHttpIdempotencyExecutionContext
{
    /// <summary>Active <c>Tx1</c> lease key when executing under two-phase idempotency; otherwise <see langword="null"/>.</summary>
    HttpIdempotencyRecordKey? ActiveKey { get; }

    /// <summary>True once <c>Tx2</c> has finalized the response snapshot for <see cref="ActiveKey"/>.</summary>
    bool IsFinalizedInTransaction { get; }

    /// <summary>Retention expiry timestamp for the finalized snapshot.</summary>
    DateTimeOffset ExpiresAtUtc { get; }

    /// <summary>Activates the current request's acquired <c>Tx1</c> lease key.</summary>
    /// <param name="key">Acquired lease key.</param>
    /// <param name="expiresAtUtc">Retention expiry timestamp.</param>
    void SetActiveLease(HttpIdempotencyRecordKey key, DateTimeOffset expiresAtUtc);

    /// <summary>Registers the canonical response-snapshot formatter supplied by endpoint conventions.</summary>
    /// <param name="formatter">Delegate translating a handler response object into a canonical snapshot.</param>
    void RegisterSnapshotFormatter(Func<object?, HttpIdempotencyResponseSnapshot> formatter);

    /// <summary>Formats a handler response using the registered formatter, or returns a fallback JSON snapshot.</summary>
    /// <param name="handlerResult">Return value produced by the Wolverine command handler.</param>
    /// <returns>Canonical snapshot ready for <c>Tx2</c> persistence.</returns>
    HttpIdempotencyResponseSnapshot FormatSnapshot(object? handlerResult);

    /// <summary>Marks the active lease as finalized inside the committing <c>Tx2</c> transaction.</summary>
    void MarkFinalizedInTransaction();
}
