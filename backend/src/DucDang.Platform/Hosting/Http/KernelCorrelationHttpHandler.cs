using System.Diagnostics;
using DucDang.Platform.Hosting.Observability;

namespace DucDang.Platform.Hosting.Http;

/// <summary>
/// Outbound <see cref="DelegatingHandler"/> propagating ambient <see cref="CorrelationContext.CurrentId"/>
/// via <c>X-Correlation-Id</c> (and W3C trace context when an <see cref="Activity"/> is active).
/// </summary>
/// <remarks>
/// Part of the unified <c>DucDang.Platform</c> library.
/// </remarks>
public sealed class KernelCorrelationHttpHandler : DelegatingHandler
{
    /// <summary>Send Async.</summary>
    /// <param name="request">request.</param>
    /// <param name="cancellationToken">cancellation Token.</param>
    /// <returns>Operation result.</returns>
    protected override Task<HttpResponseMessage> SendAsync(
        HttpRequestMessage request,
        CancellationToken cancellationToken)
    {
        var correlationId = CorrelationContext.CurrentId;
        if (!string.IsNullOrWhiteSpace(correlationId))
        {
            request.Headers.Remove(CorrelationContext.HeaderName);
            request.Headers.TryAddWithoutValidation(CorrelationContext.HeaderName, correlationId);
        }

        if (Activity.Current is { } activity && !request.Headers.Contains("traceparent"))
        {
            request.Headers.TryAddWithoutValidation("traceparent", activity.Id);
        }

        return base.SendAsync(request, cancellationToken);
    }
}
