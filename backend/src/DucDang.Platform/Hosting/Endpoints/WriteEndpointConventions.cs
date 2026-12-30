using System.Text.Json;
using DucDang.Platform.Primitives.Application.Idempotency;

namespace DucDang.Platform.Hosting.Endpoints;

/// <summary>
/// Registers canonical FastEndpoints write conventions including the two-phase HTTP idempotency snapshot formatter.
/// </summary>
/// <remarks>
/// Ensures <c>WolverineIdempotencyTransactionMiddleware</c> (in <c>DucDang.Platform.Messaging</c>) serializes responses
/// uniformly inside <c>Tx2</c> (<c>RPO = 0</c>).
/// </remarks>
public static class WriteEndpointConventions
{
    private static readonly JsonSerializerOptions s_jsonOptions = new(JsonSerializerDefaults.Web);

    /// <summary>Registers the canonical JSON response snapshot formatter on the scoped idempotency execution context.</summary>
    /// <param name="executionContext">Scoped per-request execution context.</param>
    /// <param name="defaultStatusCode">Default HTTP success status code (e.g. <c>200</c> or <c>201</c>).</param>
    public static void RegisterCanonicalSnapshotFormatter(
        IHttpIdempotencyExecutionContext executionContext,
        int defaultStatusCode = 200)
    {
        ArgumentNullException.ThrowIfNull(executionContext);
        executionContext.RegisterSnapshotFormatter(result => FormatCanonicalSnapshot(result, defaultStatusCode));
    }

    /// <summary>Formats an arbitrary handler response object into a canonical <see cref="HttpIdempotencyResponseSnapshot"/>.</summary>
    /// <param name="result">Handler return object.</param>
    /// <param name="statusCode">HTTP status code.</param>
    /// <param name="syncHeadersJson">Optional JSON map of safe sync freshness headers.</param>
    /// <returns>Canonical snapshot ready for <c>Tx2</c> persistence.</returns>
    public static HttpIdempotencyResponseSnapshot FormatCanonicalSnapshot(
        object? result,
        int statusCode = 200,
        string? syncHeadersJson = null) =>
        new(
            StatusCode: statusCode,
            SyncHeadersJson: syncHeadersJson,
            BodyJson: result is null ? null : JsonSerializer.Serialize(result, s_jsonOptions));
}
