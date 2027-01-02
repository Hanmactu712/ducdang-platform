using FastEndpoints;

namespace Sample.WriteHost.Endpoints;

/// <summary>Request payload for the FastEndpoints reference ping route.</summary>
/// <param name="Message">Optional echo message.</param>
public sealed record SamplePingRequest(string? Message);

/// <summary>Response payload returned by <see cref="SamplePingEndpoint"/>.</summary>
/// <param name="Service">Owning service identifier.</param>
/// <param name="Echo">Echoed message or default greeting.</param>
/// <param name="TimestampUtc">UTC response timestamp.</param>
public sealed record SamplePingResponse(string Service, string Echo, DateTimeOffset TimestampUtc);

/// <summary>
/// Demonstrates registering a FastEndpoints endpoint inside <c>AddPlatformHost</c>
/// (<c>profile.EnableFastEndpoints = true</c>) with automatic OpenAPI discovery.
/// </summary>
public sealed class SamplePingEndpoint(TimeProvider timeProvider)
    : Endpoint<SamplePingRequest, SamplePingResponse>
{
    /// <inheritdoc />
    public override void Configure()
    {
        Post("/api/v1/sample/ping");
        AllowAnonymous();
        Summary(s =>
        {
            s.Summary = "FastEndpoints health-echo snippet";
            s.Description = "Verifies FastEndpoints discovery and OpenAPI generation on Sample.WriteHost.";
        });
    }

    /// <inheritdoc />
    public override Task HandleAsync(SamplePingRequest req, CancellationToken ct) =>
        SendAsync(
            new SamplePingResponse(
                Sample.Contracts.SampleTopologyCatalog.WriteServiceName,
                string.IsNullOrWhiteSpace(req.Message) ? "pong" : req.Message.Trim(),
                timeProvider.GetUtcNow()),
            cancellation: ct);
}
