using System.Collections.Concurrent;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using DucDang.Platform.Hosting.Observability;
using DucDang.Platform.Primitives.Application.Idempotency;
using DucDang.Platform.Primitives.Common;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace DucDang.Platform.Hosting.Idempotency;

/// <summary>
/// Options controlling two-phase durable HTTP <c>Idempotency-Key</c> leases and retention.
/// </summary>
/// <remarks>
/// Configuration section: <c>Idempotency</c>.
/// Default crash-recovery <c>Tx1</c> lease timeout is <c>60s</c> and completed snapshot TTL is <c>24h</c>.
/// </remarks>
public sealed class HttpIdempotencyOptions
{
    /// <summary>Configuration section name (<c>Idempotency</c>).</summary>
    public const string SectionName = "Idempotency";

    /// <summary>Crash-recovery lease duration in seconds while a request is <c>InProgress</c> (default 60s).</summary>
    public int LeaseTimeoutSeconds { get; set; } = 60;

    /// <summary>Retention duration in hours for completed/deterministic-4xx snapshots (default 24h).</summary>
    public int CompletedTtlHours { get; set; } = 24;

    /// <summary>Maximum allowed character length of client-supplied <c>Idempotency-Key</c> headers.</summary>
    public int MaxKeyLength { get; set; } = 128;

    /// <summary>Active key version identifier used when computing HMAC request fingerprints.</summary>
    public string ActiveKeyVersion { get; set; } = "v1";
}

/// <summary>
/// Endpoint metadata declaring the <see cref="IdempotencyMode"/> enforced by <see cref="HttpIdempotencyMiddleware"/>.
/// </summary>
/// <remarks>
/// Part of the unified <c>DucDang.Platform</c> library.
/// </remarks>
[AttributeUsage(AttributeTargets.Class | AttributeTargets.Method, AllowMultiple = false, Inherited = true)]
public sealed class IdempotencyModeAttribute : Attribute
{
    /// <summary>Assigned idempotency mode.</summary>
    public IdempotencyMode Mode { get; }

    /// <summary>Initializes the attribute with the target idempotency mode.</summary>
    /// <param name="mode">Endpoint idempotency execution policy.</param>
    public IdempotencyModeAttribute(IdempotencyMode mode)
    {
        Mode = mode;
    }
}

/// <summary>
/// Default scoped <see cref="IHttpIdempotencyExecutionContext"/> bridging <c>DucDang.Platform.Hosting</c>
/// and <c>DucDang.Platform.Messaging</c> <c>Tx2</c> transaction finalization.
/// </summary>
/// <remarks>
/// Lifetime: register strictly as Scoped per request (Constitution B1).
/// </remarks>
public sealed class HttpIdempotencyExecutionContext : IHttpIdempotencyExecutionContext
{
    private static readonly JsonSerializerOptions s_jsonOptions = new(JsonSerializerDefaults.Web);
    private Func<object?, HttpIdempotencyResponseSnapshot>? _formatter;

    /// <inheritdoc />
    public HttpIdempotencyRecordKey? ActiveKey { get; private set; }

    /// <inheritdoc />
    public bool IsFinalizedInTransaction { get; private set; }

    /// <inheritdoc />
    public DateTimeOffset ExpiresAtUtc { get; private set; }

    /// <inheritdoc />
    public void SetActiveLease(HttpIdempotencyRecordKey key, DateTimeOffset expiresAtUtc)
    {
        ArgumentNullException.ThrowIfNull(key);
        ActiveKey = key;
        ExpiresAtUtc = expiresAtUtc;
        IsFinalizedInTransaction = false;
    }

    /// <inheritdoc />
    public void RegisterSnapshotFormatter(Func<object?, HttpIdempotencyResponseSnapshot> formatter)
    {
        ArgumentNullException.ThrowIfNull(formatter);
        _formatter = formatter;
    }

    /// <inheritdoc />
    public HttpIdempotencyResponseSnapshot FormatSnapshot(object? handlerResult) =>
        _formatter is not null
            ? _formatter(handlerResult)
            : new HttpIdempotencyResponseSnapshot(
                StatusCode: StatusCodes.Status200OK,
                SyncHeadersJson: null,
                BodyJson: handlerResult is null ? null : JsonSerializer.Serialize(handlerResult, s_jsonOptions));

    /// <inheritdoc />
    public void MarkFinalizedInTransaction() => IsFinalizedInTransaction = true;
}

/// <summary>
/// Thread-safe in-memory <see cref="IHttpIdempotencyStore"/> suited for unit tests and single-process sandbox apps.
/// </summary>
/// <remarks>
/// Multi-replica production deployments must bind EF Core or Marten durable stores (Constitution B4, X).
/// </remarks>
public sealed class InMemoryHttpIdempotencyStore : IHttpIdempotencyStore
{
    private readonly ConcurrentDictionary<HttpIdempotencyRecordKey, HttpIdempotencyRecord> _records = new();

    /// <inheritdoc />
    public Task<IdempotencyLeaseResult> TryAcquireLeaseAsync(
        HttpIdempotencyRecord record,
        DateTimeOffset utcNow,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(record);
        var key = new HttpIdempotencyRecordKey(record.ServiceName, record.ActorScope, record.RouteKey, record.IdempotencyKey);

        while (true)
        {
            if (_records.TryAdd(key, record))
            {
                return Task.FromResult(new IdempotencyLeaseResult(IdempotencyLeaseOutcome.Acquired, record));
            }

            if (!_records.TryGetValue(key, out var existing))
            {
                continue;
            }

            if (!string.Equals(existing.RequestFingerprintHmac, record.RequestFingerprintHmac, StringComparison.Ordinal))
            {
                return Task.FromResult(new IdempotencyLeaseResult(IdempotencyLeaseOutcome.PayloadMismatch, existing));
            }

            if (existing.Status is HttpIdempotencyStatus.Completed or HttpIdempotencyStatus.FailedDeterministic)
            {
                return Task.FromResult(new IdempotencyLeaseResult(IdempotencyLeaseOutcome.Replay, existing));
            }

            if (existing.LeaseExpiresAtUtc <= utcNow)
            {
                if (_records.TryUpdate(key, record, existing))
                {
                    return Task.FromResult(new IdempotencyLeaseResult(IdempotencyLeaseOutcome.Acquired, record));
                }

                continue;
            }

            return Task.FromResult(new IdempotencyLeaseResult(IdempotencyLeaseOutcome.InProgressConflict, existing));
        }
    }

    /// <inheritdoc />
    public Task UpdatePreflightMarkerAsync(HttpIdempotencyRecordKey key, string preflightMarkerJson, CancellationToken ct = default)
    {
        if (_records.TryGetValue(key, out var existing))
        {
            existing.PreflightMarkerJson = preflightMarkerJson;
        }

        return Task.CompletedTask;
    }

    /// <inheritdoc />
    public Task StageFinalizationInCurrentTransactionAsync(
        HttpIdempotencyRecordKey key,
        HttpIdempotencyStatus status,
        HttpIdempotencyResponseSnapshot snapshot,
        DateTimeOffset expiresAtUtc,
        CancellationToken ct = default)
    {
        if (_records.TryGetValue(key, out var existing))
        {
            existing.Status = status;
            existing.ResponseStatusCode = snapshot.StatusCode;
            existing.ResponseSyncHeadersJson = snapshot.SyncHeadersJson;
            existing.ResponseBodyJson = snapshot.BodyJson;
            existing.ExpiresAtUtc = expiresAtUtc;
        }

        return Task.CompletedTask;
    }

    /// <inheritdoc />
    public Task ReleaseLeaseAsync(HttpIdempotencyRecordKey key, CancellationToken ct = default)
    {
        _records.TryRemove(key, out _);
        return Task.CompletedTask;
    }

    /// <inheritdoc />
    public Task<int> PurgeExpiredAsync(DateTimeOffset utcNow, int batchSize = 500, CancellationToken ct = default)
    {
        var purged = 0;
        foreach (var (k, v) in _records)
        {
            if (purged >= batchSize)
            {
                break;
            }

            if (v.ExpiresAtUtc <= utcNow && _records.TryRemove(k, out _))
            {
                purged++;
            }
        }

        return Task.FromResult(purged);
    }

    /// <inheritdoc />
    public Task<int> PurgeByUserAsync(Guid userId, CancellationToken ct = default)
    {
        var purged = 0;
        foreach (var (k, v) in _records)
        {
            if (v.ActorUserId == userId && _records.TryRemove(k, out _))
            {
                purged++;
            }
        }

        return Task.FromResult(purged);
    }
}

/// <summary>
/// Middleware implementing two-phase durable HTTP <c>Idempotency-Key</c> deduplication (<c>Tx1</c> lease → <c>Tx2</c> finalize).
/// </summary>
/// <remarks>
/// Fingerprints requests using keyed <c>HMAC-SHA256</c> (never unkeyed SHA-256 over PII).
/// Transient <c>5xx</c> responses or unhandled exceptions delete the <c>Tx1</c> lease so retries succeed cleanly.
/// Returns <c>409 IDEMPOTENCY_IN_PROGRESS</c> (+ <c>Retry-After</c>) on concurrent duplicates,
/// <c>422 IDEMPOTENCY_PAYLOAD_MISMATCH</c> on payload divergence, and <c>400 IDEMPOTENCY_KEY_REQUIRED</c> when missing on required routes.
/// </remarks>
public sealed class HttpIdempotencyMiddleware
{
    /// <summary>Canonical HTTP idempotency header name.</summary>
    public const string IdempotencyKeyHeader = "Idempotency-Key";

    private static readonly JsonSerializerOptions s_jsonOptions = new(JsonSerializerDefaults.Web);

    private readonly RequestDelegate _next;
    private readonly HttpIdempotencyOptions _options;
    private readonly string _serviceName;
    private readonly byte[] _hmacKey;

    /// <summary>Initializes the middleware.</summary>
    /// <param name="next">Next pipeline delegate.</param>
    /// <param name="options">Lease and retention options.</param>
    /// <param name="serviceName">Owning service identifier.</param>
    /// <param name="fingerprintHmacKey">Secret HMAC-SHA256 key from versioned key ring.</param>
    public HttpIdempotencyMiddleware(
        RequestDelegate next,
        HttpIdempotencyOptions options,
        string serviceName,
        string fingerprintHmacKey)
    {
        ArgumentNullException.ThrowIfNull(next);
        ArgumentNullException.ThrowIfNull(options);
        ArgumentException.ThrowIfNullOrWhiteSpace(serviceName);
        ArgumentException.ThrowIfNullOrWhiteSpace(fingerprintHmacKey);
        _next = next;
        _options = options;
        _serviceName = serviceName;
        _hmacKey = Encoding.UTF8.GetBytes(fingerprintHmacKey);
    }

    /// <summary>Processes an HTTP request enforcing the endpoint's configured <see cref="IdempotencyMode"/>.</summary>
    /// <param name="context">HTTP context.</param>
    /// <param name="store">Store-agnostic idempotency persistence port.</param>
    /// <param name="executionContext">Scoped bridge to <c>Tx2</c> transaction middleware.</param>
    /// <param name="timeProvider">Injected UTC clock.</param>
    /// <returns>Task completing when handled or replayed.</returns>
    public async Task InvokeAsync(
        HttpContext context,
        IHttpIdempotencyStore store,
        IHttpIdempotencyExecutionContext executionContext,
        TimeProvider timeProvider)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(store);
        ArgumentNullException.ThrowIfNull(executionContext);
        ArgumentNullException.ThrowIfNull(timeProvider);

        var mode = context.GetEndpoint()?.Metadata.GetMetadata<IdempotencyModeAttribute>()?.Mode
            ?? IdempotencyMode.OptionalTwoPhase;

        if (mode is IdempotencyMode.DomainManaged or IdempotencyMode.Excluded
            || HttpMethods.IsGet(context.Request.Method)
            || HttpMethods.IsHead(context.Request.Method)
            || HttpMethods.IsOptions(context.Request.Method))
        {
            await _next(context).ConfigureAwait(false);
            return;
        }

        var rawKey = context.Request.Headers[IdempotencyKeyHeader].FirstOrDefault()?.Trim();
        if (string.IsNullOrWhiteSpace(rawKey))
        {
            if (mode == IdempotencyMode.RequiredTwoPhase)
            {
                await WriteProblemAsync(context, StatusCodes.Status400BadRequest, PlatformErrorCodes.IdempotencyKeyRequired, "Header 'Idempotency-Key' is required.").ConfigureAwait(false);
                return;
            }

            await _next(context).ConfigureAwait(false);
            return;
        }

        if (rawKey.Length > _options.MaxKeyLength)
        {
            await WriteProblemAsync(context, StatusCodes.Status400BadRequest, PlatformErrorCodes.ValidationFailed, "Header 'Idempotency-Key' exceeds maximum length.").ConfigureAwait(false);
            return;
        }

        context.Request.EnableBuffering();
        string rawBody;
        using (var reader = new StreamReader(context.Request.Body, Encoding.UTF8, detectEncodingFromByteOrderMarks: false, leaveOpen: true))
        {
            rawBody = await reader.ReadToEndAsync(context.RequestAborted).ConfigureAwait(false);
        }

        context.Request.Body.Position = 0;

        var routeTemplate = context.Request.Path.Value ?? "/";
        var routeKey = $"{context.Request.Method.ToUpperInvariant()} {routeTemplate}";
        var actorUserId = context.Items["ActorUserId"] as Guid?;
        var actorScope = actorUserId?.ToString("D") ?? "authenticated";
        var fingerprint = ComputeFingerprint(context.Request.Method, routeTemplate, rawBody);

        var now = timeProvider.GetUtcNow();
        var recordKey = new HttpIdempotencyRecordKey(_serviceName, actorScope, routeKey, rawKey);
        var expiresAt = now.AddHours(Math.Max(1, _options.CompletedTtlHours));
        var candidate = new HttpIdempotencyRecord
        {
            ServiceName = _serviceName,
            ActorScope = actorScope,
            RouteKey = routeKey,
            IdempotencyKey = rawKey,
            RequestFingerprintHmac = fingerprint,
            FingerprintKeyVersion = _options.ActiveKeyVersion,
            Status = HttpIdempotencyStatus.InProgress,
            LeaseExpiresAtUtc = now.AddSeconds(Math.Max(5, _options.LeaseTimeoutSeconds)),
            ActorUserId = actorUserId,
            CreatedAtUtc = now,
            ExpiresAtUtc = expiresAt
        };

        var lease = await store.TryAcquireLeaseAsync(candidate, now, context.RequestAborted).ConfigureAwait(false);
        switch (lease.Outcome)
        {
            case IdempotencyLeaseOutcome.PayloadMismatch:
                await WriteProblemAsync(context, StatusCodes.Status422UnprocessableEntity, PlatformErrorCodes.IdempotencyPayloadMismatch, "Idempotency-Key was reused with a different request payload.").ConfigureAwait(false);
                return;
            case IdempotencyLeaseOutcome.InProgressConflict:
                context.Response.Headers.RetryAfter = "1";
                await WriteProblemAsync(context, StatusCodes.Status409Conflict, PlatformErrorCodes.IdempotencyInProgress, "A request with this Idempotency-Key is already in progress.").ConfigureAwait(false);
                return;
            case IdempotencyLeaseOutcome.Replay when lease.ExistingRecord is not null:
                context.Response.StatusCode = lease.ExistingRecord.ResponseStatusCode ?? StatusCodes.Status200OK;
                context.Response.ContentType = "application/json";
                if (!string.IsNullOrEmpty(lease.ExistingRecord.ResponseBodyJson))
                {
                    await context.Response.WriteAsync(lease.ExistingRecord.ResponseBodyJson, context.RequestAborted).ConfigureAwait(false);
                }

                return;
        }

        executionContext.SetActiveLease(recordKey, expiresAt);

        var originalBody = context.Response.Body;
        await using var captureStream = new MemoryStream();
        context.Response.Body = captureStream;

        try
        {
            await _next(context).ConfigureAwait(false);
            captureStream.Seek(0, SeekOrigin.Begin);
            var responseBody = await new StreamReader(captureStream, Encoding.UTF8, leaveOpen: true).ReadToEndAsync(context.RequestAborted).ConfigureAwait(false);
            captureStream.Seek(0, SeekOrigin.Begin);

            if (context.Response.StatusCode >= 500)
            {
                await store.ReleaseLeaseAsync(recordKey, CancellationToken.None).ConfigureAwait(false);
            }
            else if (!executionContext.IsFinalizedInTransaction)
            {
                var status = context.Response.StatusCode >= 400
                    ? HttpIdempotencyStatus.FailedDeterministic
                    : HttpIdempotencyStatus.Completed;
                await store.StageFinalizationInCurrentTransactionAsync(
                    recordKey,
                    status,
                    new HttpIdempotencyResponseSnapshot(context.Response.StatusCode, null, responseBody),
                    expiresAt,
                    CancellationToken.None).ConfigureAwait(false);
            }

            await captureStream.CopyToAsync(originalBody, context.RequestAborted).ConfigureAwait(false);
        }
        catch
        {
            await store.ReleaseLeaseAsync(recordKey, CancellationToken.None).ConfigureAwait(false);
            throw;
        }
        finally
        {
            context.Response.Body = originalBody;
        }
    }

    private string ComputeFingerprint(string method, string routeTemplate, string body)
    {
        var canonical = $"{method.ToUpperInvariant()}\n{routeTemplate}\n{body}";
        var mac = HMACSHA256.HashData(_hmacKey, Encoding.UTF8.GetBytes(canonical));
        return Convert.ToHexStringLower(mac);
    }

    private static async Task WriteProblemAsync(HttpContext context, int statusCode, string errorCode, string detail)
    {
        context.Response.StatusCode = statusCode;
        context.Response.ContentType = "application/problem+json";
        var problem = new ProblemDetails { Status = statusCode, Detail = detail };
        problem.Extensions["errorCode"] = errorCode;
        problem.Extensions["correlationId"] = context.Items[CorrelationContext.ItemKey]?.ToString() ?? string.Empty;
        await context.Response.WriteAsync(JsonSerializer.Serialize(problem, s_jsonOptions), context.RequestAborted).ConfigureAwait(false);
    }
}
