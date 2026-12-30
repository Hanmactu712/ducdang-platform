using DucDang.Platform.Messaging;
using DucDang.Platform.Messaging.Transports;
using DucDang.Platform.Messaging.Transports.Local;
using DucDang.Platform.Primitives.Application.Admin;
using DucDang.Platform.Primitives.Application.Messaging;
using DucDang.Platform.Primitives.Application.Security;
using DucDang.Platform.Primitives.Domain;
using DucDang.Platform.Read.GraphQL;
using HotChocolate.AspNetCore.Subscriptions;
using HotChocolate.AspNetCore.Subscriptions.Protocols;
using HotChocolate.Execution;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using NSubstitute;
using StackExchange.Redis;
using Wolverine;

namespace DucDang.Platform.Unit.Tests.Coverage;

public sealed class MessagingTransportsAndGraphQlWsTests
{
    [Fact]
    public async Task RedisPubSubBroadcastInvalidationPort_CoversInMemoryAndRedisPaths()
    {
        var localPort = new RedisPubSubBroadcastInvalidationPort();
        BroadcastEvt? receivedLocal = null;
        using var localSub = localPort.Subscribe<BroadcastEvt>("ch1", (e, _) =>
        {
            receivedLocal = e;
            return Task.CompletedTask;
        });
        var evt = new BroadcastEvt(Guid.NewGuid(), DateTimeOffset.UtcNow, "corr-1");
        await localPort.BroadcastAsync("ch1", evt);
        receivedLocal.Should().Be(evt);
        await localPort.BroadcastAsync("unsubscribed", evt);

        var redis = Substitute.For<IConnectionMultiplexer>();
        var subscriber = Substitute.For<ISubscriber>();
        var coordinator = Substitute.For<IRuntimeInvalidationReconnectCoordinator>();
        redis.GetSubscriber().Returns(subscriber);
        subscriber.PublishAsync(Arg.Any<RedisChannel>(), Arg.Any<RedisValue>(), Arg.Any<CommandFlags>())
            .Returns(Task.FromResult(1L));

        var redisPort = new RedisPubSubBroadcastInvalidationPort(redis, coordinator);
        await redisPort.BroadcastAsync("ch2", evt);
        await subscriber.Received(1).PublishAsync(Arg.Any<RedisChannel>(), Arg.Any<RedisValue>(), Arg.Any<CommandFlags>());

        redis.ConnectionRestored += Raise.Event<EventHandler<ConnectionFailedEventArgs>>(
            redis,
            new ConnectionFailedEventArgs(
                redis,
                new System.Net.IPEndPoint(System.Net.IPAddress.Loopback, 6379),
                ConnectionType.Interactive,
                ConnectionFailureType.InternalFailure,
                new IOException("reconnected"),
                "redis"));
        await Task.Delay(50);
    }

    [Fact]
    public async Task LocalInMemoryDatabaseTransportAdapter_CoversConfigurePublishSubscribeAndHealth()
    {
        var adapter = new LocalInMemoryDatabaseTransportAdapter();
        adapter.ProviderName.Should().Be(BrokerTransportOptions.ProviderLocal);

        var desc = new LogicalChannelDescriptor(
            typeof(BroadcastEvt),
            "platform.local.test",
            LogicalDeliveryMode.CompetingConsumer,
            PublisherRule.SpecificService,
            "svc-a",
            RequiresPartitionKey: false);

        var opts = new WolverineOptions();
        var cfg = new ConfigurationBuilder().Build();
        var q = adapter.ConfigureSubscription(opts, desc, "svc-b", useDurableInbox: true);
        q.Should().Contain("svc-b");
        adapter.ConfigurePublish(opts, desc);
        adapter.ConfigureTransport(opts, new BrokerTransportOptions(), [desc], "svc-a", cfg);
        await adapter.PreDeclareTopologyAsync([desc], cfg);

        var hc = adapter.CreateHealthCheck(Substitute.For<IServiceProvider>());
        (await hc.CheckHealthAsync(new HealthCheckContext())).Status.Should().Be(HealthStatus.Healthy);
    }

    [Fact]
    public async Task KernelSocketSessionInterceptor_CoversRejectAndAcceptFlows()
    {
        var validator = Substitute.For<IFirebaseTokenValidator>();
        var authService = Substitute.For<Microsoft.AspNetCore.Authorization.IAuthorizationService>();
        authService.AuthorizeAsync(
            Arg.Any<System.Security.Claims.ClaimsPrincipal>(),
            Arg.Any<object?>(),
            Arg.Any<string>())
            .Returns(Microsoft.AspNetCore.Authorization.AuthorizationResult.Success());
        var policy = new KernelGraphQlPolicyDescriptor("UserOnly");
        var interceptor = new KernelSocketSessionInterceptor(validator, policy, authorizationService: authService);

        var session = Substitute.For<ISocketSession>();
        var conn = Substitute.For<ISocketConnection>();
        var ctxData = new Dictionary<string, object?>();
        var httpCtx = new DefaultHttpContext();
        conn.HttpContext.Returns(httpCtx);
        conn.ContextData.Returns(ctxData);
        session.Connection.Returns(conn);

        var noAuthMsg = Substitute.For<IOperationMessagePayload>();
        var rejectedNoAuth = await interceptor.OnConnectAsync(session, noAuthMsg);
        rejectedNoAuth.Accepted.Should().BeFalse();

        var badSchemeMsg = new JsonPayload("{\"Authorization\":\"Basic abc\"}");
        (await interceptor.OnConnectAsync(session, badSchemeMsg)).Accepted.Should().BeFalse();

        var emptyBearerMsg = new JsonPayload("{\"Authorization\":\"Bearer   \"}");
        (await interceptor.OnConnectAsync(session, emptyBearerMsg)).Accepted.Should().BeFalse();

        validator.ValidateAsync("bad", Arg.Any<CancellationToken>()).Returns((FirebaseClaims?)null);
        var invalidMsg = new JsonPayload("{\"Authorization\":\"Bearer bad\"}");
        (await interceptor.OnConnectAsync(session, invalidMsg)).Accepted.Should().BeFalse();

        var uid = Guid.NewGuid();
        validator.ValidateAsync("good", Arg.Any<CancellationToken>())
            .Returns(new FirebaseClaims(uid, "fb-1", "a@example.com", IsAnonymous: false, EmailVerified: true));
        var goodMsg = new JsonPayload("{\"Authorization\":\"Bearer good\"}");
        var accepted = await interceptor.OnConnectAsync(session, goodMsg);
        accepted.Accepted.Should().BeTrue();
        ctxData[KernelSocketSessionInterceptor.SocketUserIdKey].Should().Be(uid);

        await interceptor.OnCloseAsync(session);
    }

    private sealed class JsonPayload(string json) : IOperationMessagePayload
    {
        private readonly System.Text.Json.JsonDocument _doc = System.Text.Json.JsonDocument.Parse(json);
        public System.Text.Json.JsonElement? Payload => _doc.RootElement;
        T? IOperationMessagePayload.As<T>() where T : class => System.Text.Json.JsonSerializer.Deserialize<T>(json);
    }

    public sealed record BroadcastEvt(Guid EventId, DateTimeOffset OccurredOnUtc, string CorrelationId) : IIntegrationEvent;
}
