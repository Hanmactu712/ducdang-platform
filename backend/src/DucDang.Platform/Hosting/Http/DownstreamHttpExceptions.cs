namespace DucDang.Platform.Hosting.Http;

/// <summary>
/// Raised when a downstream HTTP client's circuit breaker is open, decoupling services from Polly types.
/// </summary>
/// <remarks>
/// Part of the unified <c>DucDang.Platform</c> library.
/// </remarks>
public sealed class DownstreamCircuitOpenException(string clientName, Exception innerException)
    : Exception($"Downstream circuit breaker is open for HTTP client '{clientName}'.", innerException)
{
    /// <summary>Client Name.</summary>
    public string ClientName { get; } = clientName;
}

/// <summary>
/// Raised when an outbound downstream HTTP call exceeds its configured timeout, decoupling services from Polly types.
/// </summary>
/// <remarks>
/// Part of the unified <c>DucDang.Platform</c> library.
/// </remarks>
public sealed class DownstreamTimeoutException(string clientName, Exception innerException)
    : Exception($"Downstream HTTP call timed out for client '{clientName}'.", innerException)
{
    /// <summary>Client Name.</summary>
    public string ClientName { get; } = clientName;
}
