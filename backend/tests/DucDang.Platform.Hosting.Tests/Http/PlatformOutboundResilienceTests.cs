using System.Net;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using DucDang.Platform.Hosting.Http;

namespace DucDang.Platform.Hosting.Tests.Http;

/// <summary>
/// Verifies Polly v8 outbound HTTP resilience retries transient idempotent calls, avoids retrying non-idempotent POSTs,
/// and enforces configured per-client options.
/// </summary>
/// <remarks>
/// Part of the unified <c>DucDang.Platform</c> library.
/// </remarks>
public sealed class PlatformOutboundResilienceTests
{
    private sealed class CountingHandler(Func<HttpRequestMessage, int, HttpResponseMessage> responder) : HttpMessageHandler
    {
        public int CallCount { get; private set; }
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            CallCount++;
            return Task.FromResult(responder(request, CallCount));
        }
    }

    [Fact]
    public async Task ResilienceClient_RetriesTransientGet_AndDoesNotRetryNonIdempotentPost()
    {
        var services = new ServiceCollection();
        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["HttpClients:ext:TimeoutSeconds"] = "5",
                ["HttpClients:ext:MaxRetries"] = "2",
                ["HttpClients:ext:BaseDelayMs"] = "1"
            })
            .Build();

        var getHandler = new CountingHandler((_, n) =>
            n < 3 ? new HttpResponseMessage(HttpStatusCode.ServiceUnavailable) : new HttpResponseMessage(HttpStatusCode.OK));
        var postHandler = new CountingHandler((_, _) => new HttpResponseMessage(HttpStatusCode.ServiceUnavailable));

        services.AddPlatformHttpClient("ext", config);
        var sp = services.BuildServiceProvider();

        var getInvoker = PlatformHttpClientExtensions.CreateResilientInvoker("ext", new PlatformHttpClientOptions { TimeoutSeconds = 5, MaxRetries = 2, BaseDelayMs = 1 }, getHandler);
        var getResp = await getInvoker.SendAsync(new HttpRequestMessage(HttpMethod.Get, "https://example.com/status"), CancellationToken.None);
        getResp.StatusCode.Should().Be(HttpStatusCode.OK);
        getHandler.CallCount.Should().Be(3);

        var postInvoker = PlatformHttpClientExtensions.CreateResilientInvoker("ext", new PlatformHttpClientOptions { TimeoutSeconds = 5, MaxRetries = 2, BaseDelayMs = 1 }, postHandler);
        var postResp = await postInvoker.SendAsync(new HttpRequestMessage(HttpMethod.Post, "https://example.com/charge"), CancellationToken.None);
        postResp.StatusCode.Should().Be(HttpStatusCode.ServiceUnavailable);
        postHandler.CallCount.Should().Be(1);
    }
}
