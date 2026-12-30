using System.Diagnostics;
using DucDang.Platform.Hosting.Observability;
using Microsoft.AspNetCore.Http;

namespace DucDang.Platform.Hosting.Tests.Observability;

/// <summary>
/// Verifies correlation middleware, W3C trace propagation, and OpenTelemetry span tag redaction.
/// </summary>
/// <remarks>
/// Part of the unified <c>DucDang.Platform</c> library.
/// </remarks>
public sealed class TracingAndRedactionTests
{
    [Fact]
    public async Task CorrelationIdMiddleware_PropagatesHeaderAndContext()
    {
        var httpContext = new DefaultHttpContext();
        httpContext.Request.Headers[CorrelationContext.HeaderName] = "req-corr-99";
        string? observedInPipeline = null;

        var mw = new CorrelationIdMiddleware(_ =>
        {
            observedInPipeline = CorrelationContext.CurrentId;
            return Task.CompletedTask;
        });

        await mw.InvokeAsync(httpContext);

        observedInPipeline.Should().Be("req-corr-99");
        httpContext.Response.Headers[CorrelationContext.HeaderName].ToString().Should().Be("req-corr-99");
    }

    [Fact]
    public void RedactingActivityProcessor_RedactsSensitiveHeadersQueryAndTags()
    {
        using var source = new ActivitySource("test.source");
        using var listener = new ActivityListener
        {
            ShouldListenTo = _ => true,
            Sample = (ref ActivityCreationOptions<ActivityContext> _) => ActivitySamplingResult.AllData
        };
        ActivitySource.AddActivityListener(listener);

        using var activity = source.StartActivity("op");
        activity.Should().NotBeNull();
        activity!.SetTag("http.request.header.authorization", "Bearer secret-jwt");
        activity.SetTag("url.full", "https://example.com/hook?token=abc123&page=2");
        activity.SetTag("apiKey", "sk-very-secret-1234567890");
        activity.SetTag("promptTokens", 123);

        var processor = new RedactingActivityProcessor();
        processor.OnEnd(activity);

        activity.GetTagItem("http.request.header.authorization").Should().Be("[REDACTED]");
        activity.GetTagItem("url.full").Should().Be("https://example.com/hook?token=[REDACTED]&page=2");
        activity.GetTagItem("apiKey").Should().Be("[REDACTED]");
        activity.GetTagItem("promptTokens").Should().Be(123);
    }
}
