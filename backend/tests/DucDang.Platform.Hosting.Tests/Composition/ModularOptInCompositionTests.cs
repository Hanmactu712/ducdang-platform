using DucDang.Platform.Hosting.Hosting;
using DucDang.Platform.Primitives.Application.Sync;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;

namespace DucDang.Platform.Hosting.Tests.Composition;

/// <summary>
/// Verifies selective opt-in host composition, neutral layered defaults, fail-fast config validation,
/// and conditional Redis requirement in Staging/Production.
/// </summary>
/// <remarks>
/// Part of the unified <c>DucDang.Platform</c> library.
/// </remarks>
public sealed class ModularOptInCompositionTests
{
    [Fact]
    public void MinimalHost_DisablesOptionalCapabilities_AndRequiresNoRedisInProduction()
    {
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions
        {
            EnvironmentName = Environments.Production
        });
        builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Platform:ServiceName"] = "minimal-app",
            ["Firebase:ProjectId"] = "test-project",
            ["Cors:AllowedOrigins:0"] = "https://app.example.com",
            ["AllowedHosts"] = "*"
        });

        builder.AddPlatformHost("minimal-app", profile =>
        {
            profile.HostRole = HostRole.WriteOnly;
            profile.EnableFastEndpoints = false;
            profile.EnableGraphQl = false;
            profile.EnableWebSockets = false;
            profile.EnableDistributedRateLimiting = false;
            profile.EnableCloudBrokerLiveRuntimeOverrides = false;
        });

        using var app = builder.Build();
        app.UsePlatformHost();

        var wire = app.Services.GetRequiredService<IOptions<PlatformWireConventionsOptions>>().Value;
        wire.SyncVersionHeader.Should().Be("X-Sync-Version");
        wire.MinSyncVersionHeader.Should().Be("X-Min-Sync-Version");
        wire.SourceServiceHeader.Should().Be("x-source-service");
        wire.WebSocketRevokeChannel.Should().Be("ws:revoke");

        var hostOpts = app.Services.GetRequiredService<IOptions<PlatformHostOptions>>().Value;
        hostOpts.ServiceName.Should().Be("minimal-app");
        hostOpts.ShutdownDrainTimeoutSeconds.Should().Be(30);
    }

    [Theory]
    [InlineData(true, false, false)]
    [InlineData(false, true, false)]
    [InlineData(false, false, true)]
    public void ProductionHost_MissingRedis_FailsFastWhenDistributedFeatureEnabled(
        bool liveSubscriptions,
        bool distributedRateLimit,
        bool cloudBrokerOverrides)
    {
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions
        {
            EnvironmentName = Environments.Production
        });
        builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Platform:ServiceName"] = "dist-app",
            ["Firebase:ProjectId"] = "test-project",
            ["Cors:AllowedOrigins:0"] = "https://app.example.com",
            ["AllowedHosts"] = "*"
        });

        builder.AddPlatformHost("dist-app", profile =>
        {
            profile.HostRole = HostRole.Combined;
            profile.EnableFastEndpoints = false;
            profile.EnableGraphQlSubscriptions = liveSubscriptions;
            profile.EnableDistributedRateLimiting = distributedRateLimit;
            profile.EnableCloudBrokerLiveRuntimeOverrides = cloudBrokerOverrides;
        });

        var act = () =>
        {
            using var app = builder.Build();
            app.Services.GetRequiredService<IOptions<PlatformHostOptions>>().Value.ToString();
        };

        act.Should().Throw<OptionsValidationException>()
            .WithMessage("*Redis*");
    }

    [Fact]
    public void InvalidServiceName_FailsFastAtStartupWithoutLeakingSecrets()
    {
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions
        {
            EnvironmentName = Environments.Production
        });
        builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Platform:ServiceName"] = "INVALID NAME!",
            ["ConnectionStrings:Redis"] = "rediss://super-secret-password@host:6380"
        });

        builder.AddPlatformHost("INVALID NAME!", profile => profile.EnableFastEndpoints = false);

        var act = () =>
        {
            using var app = builder.Build();
            _ = app.Services.GetRequiredService<IOptions<PlatformHostOptions>>().Value;
        };

        act.Should().Throw<OptionsValidationException>()
            .Which.Message.Should().NotContain("super-secret-password");
    }
}
