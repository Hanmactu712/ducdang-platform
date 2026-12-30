using System.Diagnostics;
using Microsoft.AspNetCore.Http;
using Serilog.Context;

namespace DucDang.Platform.Hosting.Observability;

/// <summary>
/// ASP.NET Core middleware validating or generating end-to-end <c>CorrelationId</c>, stamping <see cref="Activity.Current"/>,
/// pushing to Serilog <see cref="LogContext"/>, and echoing the header on HTTP responses.
/// </summary>
/// <remarks>
/// Executes at Step 2 of the fixed 12-step HTTP pipeline (Constitution B1, VII).
/// </remarks>
public sealed class CorrelationIdMiddleware
{
    private readonly RequestDelegate _next;

    /// <summary>Initializes the middleware with the next pipeline delegate.</summary>
    /// <param name="next">Downstream request delegate.</param>
    public CorrelationIdMiddleware(RequestDelegate next)
    {
        ArgumentNullException.ThrowIfNull(next);
        _next = next;
    }

    /// <summary>Establishes ambient correlation context for the current HTTP request.</summary>
    /// <param name="context">Active HTTP context.</param>
    /// <returns>Task completing when the downstream pipeline finishes.</returns>
    public async Task InvokeAsync(HttpContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        var rawHeader = context.Request.Headers[CorrelationContext.HeaderName].FirstOrDefault();
        var correlationId = CorrelationContext.NormalizeOrCreate(rawHeader);

        context.Items[CorrelationContext.ItemKey] = correlationId;
        context.Response.Headers[CorrelationContext.HeaderName] = correlationId;
        context.Response.OnStarting(() =>
        {
            context.Response.Headers[CorrelationContext.HeaderName] = correlationId;
            return Task.CompletedTask;
        });

        if (Activity.Current is { } activity)
        {
            activity.SetTag("correlation_id", correlationId);
            activity.SetBaggage("correlation_id", correlationId);
        }

        using (CorrelationContext.BeginScope(correlationId))
        using (LogContext.PushProperty(CorrelationContext.ItemKey, correlationId))
        {
            await _next(context).ConfigureAwait(false);
        }
    }
}
