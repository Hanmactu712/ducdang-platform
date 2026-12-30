using DucDang.Platform.Hosting.Configuration;
using DucDang.Platform.Hosting.Http;
using DucDang.Platform.Messaging.Deduplication;
using DucDang.Platform.Messaging.Transports.Local;
using DucDang.Platform.Messaging.Validation;
using DucDang.Platform.Primitives.Application.Messaging;
using DucDang.Platform.Primitives.Domain;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;
using NSubstitute;
using Wolverine;

namespace DucDang.Platform.Unit.Tests.Coverage;

public sealed class EnvelopeAndMessagingCoverageTests
{
    [Fact]
    public void KernelMessagingOptionsValidator_CoversAllBounds()
    {
        var v = new KernelMessagingOptionsValidator();
        v.Validate(null, new KernelMessagingOptions()).Succeeded.Should().BeTrue();
        v.Validate(null, new KernelMessagingOptions
        {
            MaxPayloadBytes = 10,
            MaxDeadLetterBodyBytes = 2000,
            RetentionDays = 0,
            RetentionSweepIntervalMinutes = 1,
            DlqMetricsPollIntervalSeconds = 1,
            RetryCooldownMs = []
        }).Failed.Should().BeTrue();
    }

    [Fact]
    public void KernelIncomingEnvelopeValidator_CoversOversizedMetadataAndTruncation()
    {
        var opts = new KernelMessagingOptions { MaxPayloadBytes = 50, MaxDeadLetterBodyBytes = 32 };
        var bigEnv = new Envelope { Data = new byte[100], Destination = new Uri("rabbitmq://queue/test") };
        var decision = KernelIncomingEnvelopeValidator.EvaluatePreDeserialization(bigEnv, new HashSet<Type>(), opts);
        decision.Action.Should().Be(EnvelopeValidationAction.DeadLetter);
        bigEnv.Data!.Length.Should().BeLessThanOrEqualTo(32);

        var okEvent = new TestEvt(Guid.NewGuid(), DateTimeOffset.UtcNow, "corr-1");
        KernelIncomingEnvelopeValidator.ValidateIntegrationEventMetadata(okEvent);
        var badId = () => KernelIncomingEnvelopeValidator.ValidateIntegrationEventMetadata(new TestEvt(Guid.Empty, DateTimeOffset.UtcNow, "corr-1"));
        badId.Should().Throw<InvalidIntegrationEventMetadataException>();
        var badTime = () => KernelIncomingEnvelopeValidator.ValidateIntegrationEventMetadata(new TestEvt(Guid.NewGuid(), default, "corr-1"));
        badTime.Should().Throw<InvalidIntegrationEventMetadataException>();
        var badCorr = () => KernelIncomingEnvelopeValidator.ValidateIntegrationEventMetadata(new TestEvt(Guid.NewGuid(), DateTimeOffset.UtcNow, ""));
        badCorr.Should().Throw<InvalidIntegrationEventMetadataException>();

        var stubEnv = new Envelope(okEvent) { Destination = new Uri("stub://local") };
        KernelIncomingEnvelopeValidator.Before(stubEnv).Should().Be(HandlerContinuation.Continue);
    }

    [Fact]
    public async Task BoundedEventDeduplicator_And_LocalBroadcastPort_Work()
    {
        var dedup = new BoundedEventDeduplicator();
        var id = Guid.NewGuid();
        dedup.TryMarkProcessed(id).Should().BeTrue();
        dedup.TryMarkProcessed(id).Should().BeFalse();

        var port = new LocalBroadcastInvalidationPort();
        TestEvt? seen = null;
        using var sub = port.Subscribe<TestEvt>("ch", (e, _) => { seen = e; return Task.CompletedTask; });
        var evt = new TestEvt(Guid.NewGuid(), DateTimeOffset.UtcNow, "c1");
        await port.BroadcastAsync("ch", evt);
        seen.Should().Be(evt);
    }

    [Fact]
    public async Task KernelHttpClientExtensions_And_SecretFileSourceGuard_CoverBranches()
    {
        var calls = 0;
        var handler = new KernelResilienceHttpHandler("demo", new KernelHttpClientOptions())
        {
            InnerHandler = new StubHandler(_ =>
            {
                calls++;
                return new HttpResponseMessage(System.Net.HttpStatusCode.OK);
            })
        };
        using var client = new HttpClient(handler);
        (await client.GetAsync("https://example.com")).StatusCode.Should().Be(System.Net.HttpStatusCode.OK);
        using var post = new HttpRequestMessage(HttpMethod.Post, "https://example.com");
        post.Headers.Add("Idempotency-Key", "k1");
        (await client.SendAsync(post)).StatusCode.Should().Be(System.Net.HttpStatusCode.OK);
        calls.Should().Be(2);

        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?> { ["SafeKey"] = "ok" })
            .Build();
        var env = Substitute.For<IHostEnvironment>();
        env.EnvironmentName.Returns(Environments.Production);
        var act = () => KernelSecretFileSourceGuard.ValidateNoLiteralSecretsInJsonProviders(
            config,
            env,
            new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "Api:Secret" });
        act.Should().NotThrow();
    }

    private sealed class StubHandler(Func<HttpRequestMessage, HttpResponseMessage> fn) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            Task.FromResult(fn(request));
    }

    public sealed record TestEvt(Guid EventId, DateTimeOffset OccurredOnUtc, string CorrelationId) : IIntegrationEvent;
}
