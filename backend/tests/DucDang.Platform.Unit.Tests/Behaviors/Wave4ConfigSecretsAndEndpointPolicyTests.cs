using DucDang.Platform.Hosting.Configuration;
using DucDang.Platform.Hosting.Hosting;
using DucDang.Platform.Hosting.Security;
using DucDang.Platform.Messaging.Validation;
using DucDang.Platform.Primitives.Application.Configuration;
using DucDang.Platform.Primitives.Application.Messaging;
using DucDang.Platform.Primitives.Domain;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using NSubstitute;
using Wolverine;

namespace DucDang.Platform.Unit.Tests.Coverage;

public sealed class Wave4ConfigSecretsAndEndpointPolicyTests
{
    [Fact]
    public void KernelSecretResolver_And_ConfigurationExtensions_CoverAllBranches()
    {
        var devEnv = Substitute.For<IHostEnvironment>();
        devEnv.EnvironmentName.Returns(Environments.Development);
        var prodEnv = Substitute.For<IHostEnvironment>();
        prodEnv.EnvironmentName.Returns(Environments.Production);

        KernelSecretResolver.IsSecretReference(null).Should().BeFalse();
        KernelSecretResolver.IsSecretReference("plain").Should().BeFalse();
        KernelSecretResolver.IsSecretReference("env://MY_VAR").Should().BeTrue();
        KernelSecretResolver.IsSecretReference("secret://my/key").Should().BeTrue();

        var lowSource = Substitute.For<ISecretSource>();
        lowSource.Priority.Returns(1);
        lowSource.TryGetSecret("k1", out Arg.Any<string?>()).Returns(x => { x[1] = "low"; return true; });
        var highSource = Substitute.For<ISecretSource>();
        highSource.Priority.Returns(10);
        highSource.TryGetSecret("k1", out Arg.Any<string?>()).Returns(x => { x[1] = "high"; return true; });

        var resolver = new KernelSecretResolver([lowSource, highSource], devEnv, new KernelSecretOptions { AllowDevelopmentFallbacks = true });
        resolver.Resolve("plain").Should().Be("plain");
        resolver.Resolve("").Should().Be("");
        resolver.Resolve("env://k1").Should().Be("high");
        resolver.Resolve("secret://missing-in-dev").Should().NotBeNullOrEmpty();
        resolver.ResolveRequired("env://k1", "App:Key").Should().Be("high");
        var emptyRef = () => resolver.Resolve("env://   ", "App:Key");
        emptyRef.Should().Throw<InvalidOperationException>();

        var prodResolver = new KernelSecretResolver([], prodEnv, new KernelSecretOptions { AllowDevelopmentFallbacks = true });
        prodResolver.Resolve("secret://missing-in-prod").Should().BeNull();
        var missingReq = () => prodResolver.ResolveRequired("secret://missing-in-prod", "App:Key");
        missingReq.Should().Throw<InvalidOperationException>();

        var cfg = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?> { ["App:S"] = "secret://k1" })
            .AddKernelSecretResolution(devEnv, o => o.AdditionalSources.Add(highSource))
            .Build();
        cfg["App:S"].Should().Be("high");

        var services = new ServiceCollection();
        services.AddSingleton(devEnv);
        services.AddKernelSecretResolver(o => o.AllowDevelopmentFallbacks = true);
        services.AddKernelSecretSource<StubSecretSource>();
        services.RegisterSecretKeys("Custom:SecretA", "Custom:SecretB");
        using var sp = services.BuildServiceProvider();
        sp.GetRequiredService<IKernelSecretResolver>().Should().NotBeNull();
        sp.GetRequiredService<KernelRegisteredSecretKeySet>().Keys.Should().Contain("Custom:SecretA");
    }

    [Fact]
    public void KernelEndpointPolicyValidator_ValidatesAllEndpointMetadataCases()
    {
        var devEnv = Substitute.For<IHostEnvironment>();
        devEnv.EnvironmentName.Returns(Environments.Development);

        var okBuilder = WebApplication.CreateBuilder();
        okBuilder.Services.AddAuthorization(o => o.AddPolicy("UserOnly", p => p.RequireAuthenticatedUser()));
        using (var app = okBuilder.Build())
        {
            app.MapGet("/health/live", () => "ok");
            app.MapGet("/swagger/v1/swagger.json", () => "{}");
            app.MapGet("/public/ping", () => "ok").AllowAnonymous();
            app.MapGet("/private/item", () => "ok").RequireAuthorization("UserOnly");
            app.MapGet("/custom/hook", () => "ok").RequireAuthorization(new AuthorizeAttribute { AuthenticationSchemes = "HookScheme" });

            var opts = new KernelAuthorizationOptions
            {
                AnonymousAllowList = ["GET /public/ping"],
                CustomAuthSchemes = ["HookScheme"]
            };
            var act = () => KernelEndpointPolicyValidator.ValidateAllEndpointsHavePolicy(app, opts, devEnv);
            act.Should().NotThrow();
        }

        var badBuilder = WebApplication.CreateBuilder();
        badBuilder.Services.AddAuthorization();
        using (var badApp = badBuilder.Build())
        {
            badApp.MapGet("/unprotected", () => "bad");
            badApp.MapGet("/bare-auth", () => "bad").RequireAuthorization();
            badApp.MapGet("/unlisted-anon", () => "bad").AllowAnonymous();

            var act = () => KernelEndpointPolicyValidator.ValidateAllEndpointsHavePolicy(badApp, new KernelAuthorizationOptions(), devEnv);
            act.Should().Throw<InvalidOperationException>()
                .WithMessage("*unprotected*")
                .WithMessage("*bare-auth*")
                .WithMessage("*unlisted-anon*");
        }
    }

    [Fact]
    public void KernelIncomingEnvelopeValidator_CoversCatalogAuthorizationAndPartitionKeyRules()
    {
        var prev = PlatformTopologyRegistry.Current;
        try
        {
            PlatformTopologyRegistry.Current = new TestTopology();
            var opts = new KernelMessagingOptions();
            var subscribed = new HashSet<Type> { typeof(SpecificEvt), typeof(SelfEvt) };

            // Unsubscribed catalog event -> DiscardUnsubscribed
            var unsubEnv = new Envelope
            {
                Destination = new Uri("rabbitmq://queue/test"),
                MessageType = typeof(UnsubscribedEvt).FullName
            };
            KernelIncomingEnvelopeValidator.EvaluateIncomingEnvelope(unsubEnv, subscribed, "svc-a", opts)
                .Action.Should().Be(EnvelopeValidationAction.DiscardUnsubscribed);

            // SpecificService mismatch -> DeadLetter
            var mismatchEnv = new Envelope
            {
                Destination = new Uri("rabbitmq://queue/test"),
                MessageType = typeof(SpecificEvt).FullName
            };
            mismatchEnv.Headers["x-source-service"] = "evil-svc";
            KernelIncomingEnvelopeValidator.EvaluateIncomingEnvelope(mismatchEnv, subscribed, "svc-b", opts)
                .Action.Should().Be(EnvelopeValidationAction.DeadLetter);

            // Missing partition key -> DeadLetter
            var noPkEnv = new Envelope(new SpecificEvt(Guid.NewGuid(), DateTimeOffset.UtcNow, "c1"))
            {
                Destination = new Uri("rabbitmq://queue/test"),
                MessageType = typeof(SpecificEvt).FullName
            };
            noPkEnv.Headers["x-source-service"] = "svc-a";
            KernelIncomingEnvelopeValidator.EvaluateIncomingEnvelope(noPkEnv, subscribed, "svc-b", opts)
                .Action.Should().Be(EnvelopeValidationAction.DeadLetter);

            // Valid SpecificService with partition key -> Proceed
            noPkEnv.Headers["x-partition-key"] = "pk-1";
            KernelIncomingEnvelopeValidator.EvaluateIncomingEnvelope(noPkEnv, subscribed, "svc-b", opts)
                .Action.Should().Be(EnvelopeValidationAction.Proceed);

            // SelfService mismatch -> DeadLetter
            var selfEnv = new Envelope
            {
                Destination = new Uri("rabbitmq://queue/test"),
                MessageType = typeof(SelfEvt).FullName
            };
            selfEnv.Headers["x-source-service"] = "other-svc";
            KernelIncomingEnvelopeValidator.EvaluateIncomingEnvelope(selfEnv, subscribed, "svc-a", opts)
                .Action.Should().Be(EnvelopeValidationAction.DeadLetter);

            // Unknown external message -> DeadLetter
            var unknownEnv = new Envelope
            {
                Destination = new Uri("rabbitmq://queue/test"),
                MessageType = "TotallyUnknownEvent"
            };
            KernelIncomingEnvelopeValidator.EvaluateIncomingEnvelope(unknownEnv, subscribed, "svc-a", opts)
                .Action.Should().Be(EnvelopeValidationAction.DeadLetter);
        }
        finally
        {
            PlatformTopologyRegistry.Current = prev;
        }
    }

    private sealed class StubSecretSource : ISecretSource
    {
        public string Name => "stub";
        public int Priority => 5;
        public bool TryGetSecret(string secretKey, out string? value)
        {
            value = "v";
            return true;
        }
    }

    public sealed record SpecificEvt(Guid EventId, DateTimeOffset OccurredOnUtc, string CorrelationId) : IIntegrationEvent;
    public sealed record SelfEvt(Guid EventId, DateTimeOffset OccurredOnUtc, string CorrelationId) : IIntegrationEvent;
    public sealed record UnsubscribedEvt(Guid EventId, DateTimeOffset OccurredOnUtc, string CorrelationId) : IIntegrationEvent;

    private sealed class TestTopology : IPlatformTopologyCatalog
    {
        private static readonly LogicalChannelDescriptor s_spec = new(typeof(SpecificEvt), "t.spec", LogicalDeliveryMode.CompetingConsumer, PublisherRule.SpecificService, "svc-a", RequiresPartitionKey: true);
        private static readonly LogicalChannelDescriptor s_self = new(typeof(SelfEvt), "t.self", LogicalDeliveryMode.Broadcast, PublisherRule.SelfService, null, RequiresPartitionKey: false);
        private static readonly LogicalChannelDescriptor s_unsub = new(typeof(UnsubscribedEvt), "t.unsub", LogicalDeliveryMode.Broadcast, PublisherRule.SpecificService, "svc-a", RequiresPartitionKey: false);

        public string RuntimeInvalidationTopicPattern => "{service}.inv";
        public IReadOnlyCollection<LogicalChannelDescriptor> LogicalEvents => [s_spec, s_self, s_unsub];
        public string GetRuntimeInvalidationTopic(string serviceName) => $"{serviceName}.inv";
        public string GetDurableQueueName(string serviceName, string topicName) => $"{serviceName}.{topicName}";
        public bool TryGetLogicalChannel(Type eventType, out LogicalChannelDescriptor? descriptor)
        {
            descriptor = LogicalEvents.FirstOrDefault(d => d.EventType == eventType);
            return descriptor is not null;
        }
        public bool TryGetLogicalChannelByMessageType(string? messageType, out LogicalChannelDescriptor? descriptor)
        {
            descriptor = LogicalEvents.FirstOrDefault(d => d.EventType.FullName == messageType || d.EventType.Name == messageType);
            return descriptor is not null;
        }
        public bool IsKnownCatalogMessageType(string? messageType) => TryGetLogicalChannelByMessageType(messageType, out _);
    }
}
