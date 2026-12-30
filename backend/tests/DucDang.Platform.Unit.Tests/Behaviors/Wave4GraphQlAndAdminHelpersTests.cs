using System.Security.Claims;
using System.Text.Json;
using DucDang.Platform.Hosting.Configuration;
using DucDang.Platform.Hosting.Endpoints;
using DucDang.Platform.Hosting.Exports;
using DucDang.Platform.Primitives.Application.Admin;
using DucDang.Platform.Primitives.Application.Security;
using DucDang.Platform.Read.GraphQL;
using HotChocolate;
using HotChocolate.AspNetCore.Subscriptions;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;

namespace DucDang.Platform.Unit.Tests.Coverage;

public sealed class Wave4GraphQlAndAdminHelpersTests
{
    [Fact]
    public void AdminConfigGraphQlMapper_MapsAllScalarKinds()
    {
        var now = DateTimeOffset.UtcNow;
        var section = new ServiceConfigSectionDto(
            "svc",
            "Rate",
            "rate",
            "Rate Limiting",
            "Desc",
            Version: 3,
            HasOverrides: true,
            UpdatedAtUtc: now,
            Fields:
            [
                new("Str", "Str", "d", "String", JsonSerializer.SerializeToElement("abc"), JsonSerializer.SerializeToElement((string?)null), true, null, null, null, false),
                new("BoolT", "BoolT", "d", "Boolean", JsonSerializer.SerializeToElement(true), JsonSerializer.SerializeToElement(false), true, null, null, null, true),
                new("Num", "Num", "d", "Integer", JsonSerializer.SerializeToElement(42), JsonSerializer.SerializeToElement(10), false, 1, 100, ["a"], false, true)
            ]);

        var mapped = AdminConfigGraphQlMapper.ToGraphQl([section]);
        mapped.Should().HaveCount(1);
        mapped[0].Fields[0].EffectiveValue.Should().Be("abc");
        mapped[0].Fields[0].DefaultValue.Should().BeEmpty();
        mapped[0].Fields[1].EffectiveValue.Should().Be("true");
        mapped[0].Fields[1].DefaultValue.Should().Be("false");
        mapped[0].Fields[2].EffectiveValue.Should().Be("42");
        mapped[0].Fields[2].MinValue.Should().Be("1");
        mapped[0].Fields[2].MaxValue.Should().Be("100");
        mapped[0].Fields[2].AllowedValues.Should().Equal("a");
    }

    [Fact]
    public async Task AdminObservationQueryHelper_ValidatesPagingLimitsAndMapsExports()
    {
        AdminObservationQueryHelper.AuditLogColumns.Should().NotBeEmpty();
        AdminObservationQueryHelper.ActivityLogColumns.Should().NotBeEmpty();
        AdminObservationQueryHelper.AuditCsvSelector.Should().NotBeNull();
        AdminObservationQueryHelper.ActivityCsvSelector.Should().NotBeNull();

        var now = DateTimeOffset.UtcNow;
        AdminObservationQueryHelper.ValidatePagingAndWindow(now.AddDays(-1), now, 1, 10);
        var badPage = () => AdminObservationQueryHelper.ValidatePaging(0, 10);
        badPage.Should().Throw<GraphQLException>();
        var badSize = () => AdminObservationQueryHelper.ValidatePaging(1, 5000);
        badSize.Should().Throw<GraphQLException>();

        AdminObservationQueryHelper.ValidateListLimit(10, 0);
        var badOffset = () => AdminObservationQueryHelper.ValidateListLimit(10, -1);
        badOffset.Should().Throw<GraphQLException>();
        var badLimit = () => AdminObservationQueryHelper.ValidateListLimit(0, 0);
        badLimit.Should().Throw<GraphQLException>();

        async IAsyncEnumerable<int> Source()
        {
            await Task.CompletedTask;
            yield return 1;
            yield return 2;
        }

        var (count, mapped) = await AdminObservationQueryHelper.MapActivityExportAsync(
            Task.FromResult((2, Source())),
            i => new AdminActivityLogDto($"e-{i}", "svc", "evt", "u", "t", "s", "ok", "c", now, false));
        count.Should().Be(2);
        var collected = new List<AdminActivityLogDto>();
        await foreach (var item in mapped)
        {
            collected.Add(item);
        }

        collected.Should().HaveCount(2);
    }

    [Fact]
    public async Task InMemoryKernelWebSocketRegistry_RegistersUnregistersAndCloses()
    {
        var registry = new InMemoryKernelWebSocketRegistry();
        var userId = Guid.NewGuid();
        var session = Substitute.For<ISocketSession>();
        var conn = Substitute.For<ISocketConnection>();
        session.Connection.Returns(conn);

        registry.Register(Guid.Empty, "ignored", session);
        registry.Register(userId, "conn-1", session);
        registry.Register(userId, "conn-2", session);
        registry.Unregister("conn-2");
        registry.Unregister("");

        (await registry.CloseUserSocketsAsync(Guid.Empty, "empty")).Should().Be(0);
        (await registry.CloseUserSocketsAsync(userId, "revoked")).Should().Be(1);
        await conn.Received(1).CloseAsync("revoked", 4401, Arg.Any<CancellationToken>());
        (await registry.CloseUserSocketsAsync(userId, "again")).Should().Be(0);
    }

    [Fact]
    public async Task HttpContextCallerExtensions_And_AdminRuntimeConfigEndpointHelper_CoverBranches()
    {
        var uid = Guid.NewGuid();
        var identity = Substitute.For<ICurrentIdentity>();
        identity.UserId.Returns(uid);
        new DefaultHttpContext().TryResolveUserId(identity).Should().Be(uid);

        var claimCtx = new DefaultHttpContext
        {
            User = new ClaimsPrincipal(new ClaimsIdentity([new Claim("sub", uid.ToString("D"))], "test"))
        };
        claimCtx.TryResolveUserId(null).Should().Be(uid);
        new DefaultHttpContext().TryResolveUserId(null).Should().BeNull();

        var services = new ServiceCollection().BuildServiceProvider();
        var unauthCtx = new DefaultHttpContext { RequestServices = services };
        unauthCtx.Response.Body = new MemoryStream();
        var catalog = new EmptyCatalog();
        var store = Substitute.For<IRuntimeConfigOverrideStore>();
        var provider = new RuntimeConfigOverrideProvider();
        provider.Load();
        var cfg = new ConfigurationBuilder().Build();
        var baseline = RuntimeConfigBaselineSnapshot.Capture(cfg, catalog, provider);
        var mutationSvc = new RuntimeConfigMutationService(
            catalog,
            store,
            provider,
            baseline,
            Substitute.For<IAdminAuditWriter>(),
            Substitute.For<IRuntimeConfigInvalidationDispatcher>(),
            TimeProvider.System,
            NullLogger<RuntimeConfigMutationService>.Instance);

        var anonIdentity = Substitute.For<ICurrentIdentity>();
        anonIdentity.UserId.Returns((Guid?)null);
        (await AdminRuntimeConfigEndpointHelper.HandleUpdateAsync(unauthCtx, "Missing", null, mutationSvc, anonIdentity, cfg, CancellationToken.None)).Should().BeNull();
        unauthCtx.Response.StatusCode.Should().Be(StatusCodes.Status401Unauthorized);

        var nullBodyCtx = new DefaultHttpContext { RequestServices = services };
        nullBodyCtx.Response.Body = new MemoryStream();
        (await AdminRuntimeConfigEndpointHelper.HandleUpdateAsync(nullBodyCtx, "Missing", null, mutationSvc, identity, cfg, CancellationToken.None)).Should().BeNull();
        nullBodyCtx.Response.StatusCode.Should().Be(StatusCodes.Status422UnprocessableEntity);

        var notFoundCtx = new DefaultHttpContext { RequestServices = services };
        notFoundCtx.Response.Body = new MemoryStream();
        (await AdminRuntimeConfigEndpointHelper.HandleResetAsync(
            notFoundCtx,
            "Missing",
            new ResetRuntimeConfigHttpRequest(null, 0, "reason"),
            mutationSvc,
            identity,
            cfg,
            CancellationToken.None)).Should().BeNull();
        notFoundCtx.Response.StatusCode.Should().Be(StatusCodes.Status404NotFound);
    }

    private sealed class EmptyCatalog : IRuntimeConfigCatalog
    {
        public string ServiceName => "demo";
        public IReadOnlyList<RuntimeConfigSectionDescriptor> Sections => [];
    }
}
