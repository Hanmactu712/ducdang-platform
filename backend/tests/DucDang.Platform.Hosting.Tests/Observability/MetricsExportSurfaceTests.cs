using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using DucDang.Platform.Hosting.Hosting;
using DucDang.Platform.Hosting.Observability;

namespace DucDang.Platform.Hosting.Tests.Observability;

/// <summary>
/// Verifies OTLP-first metrics default (zero public <c>/metrics</c> GET route), opt-in <c>ConfigureMetrics</c> hook,
/// and delegate-injected <c>MapPlatformMetricsEndpoint</c> fail-fast security guards.
/// </summary>
public sealed class MetricsExportSurfaceTests
{
    [Fact]
    public void DefaultMetrics_WithNullCallback_MapsZeroPublicMetricsRoute()
    {
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions { EnvironmentName = "Testing" });
        builder.Services.AddPlatformObservability("metrics-default", builder.Configuration, builder.Environment);
        using var app = builder.Build();
        app.MapPlatformMetricsEndpoint();

        var endpoints = ((IEndpointRouteBuilder)app).DataSources.SelectMany(d => d.Endpoints).OfType<RouteEndpoint>().ToList();
        endpoints.Should().NotContain(re => string.Equals(re.RoutePattern.RawText, "/metrics", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void ExposeInternalScrapeEndpoint_WithoutPortOrPolicy_FailsValidationOnStart()
    {
        var validator = new PlatformMetricsOptionsValidator();
        var result = validator.Validate(null, new PlatformMetricsOptions
        {
            ExposeInternalScrapeEndpoint = true,
            InternalScrapePort = null,
            ScrapeAuthorizationPolicy = null
        });

        result.Failed.Should().BeTrue();
        result.FailureMessage.Should().Contain("InternalScrapePort");
    }

    [Fact]
    public void ExposeInternalScrapeEndpoint_WithoutCallback_ThrowsInvalidOperationException()
    {
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions { EnvironmentName = "Testing" });
        builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Observability:Metrics:ExposeInternalScrapeEndpoint"] = "true",
            ["Observability:Metrics:InternalScrapePort"] = "9090"
        });
        builder.Services.AddPlatformObservability("metrics-missing-cb", builder.Configuration, builder.Environment);

        using var app = builder.Build();
        var act = () => app.MapPlatformMetricsEndpoint(mapScrapeEndpoint: null);

        act.Should().Throw<InvalidOperationException>()
            .WithMessage("*mapScrapeEndpoint*")
            .WithMessage("*ConfigureMetrics*");
    }

    [Theory]
    [InlineData(9090, null)]
    [InlineData(null, "MetricsScrape")]
    [InlineData(9090, "MetricsScrape")]
    public void ExposeInternalScrapeEndpoint_WithCallback_EnforcesPortAndOrAuthorizationPolicy(int? port, string? policy)
    {
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions { EnvironmentName = "Testing" });
        builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Observability:Metrics:ExposeInternalScrapeEndpoint"] = "true",
            ["Observability:Metrics:InternalScrapePort"] = port?.ToString(),
            ["Observability:Metrics:ScrapeAuthorizationPolicy"] = policy
        });
        builder.Services.AddAuthorization(opts => opts.AddPolicy("MetricsScrape", p => p.RequireAuthenticatedUser()));
        builder.Services.AddPlatformObservability("metrics-optin", builder.Configuration, builder.Environment);

        using var app = builder.Build();
        app.MapPlatformMetricsEndpoint((endpoints, path) => endpoints.MapGet(path, () => Results.Ok("# metrics")));

        var endpoint = ((IEndpointRouteBuilder)app).DataSources
            .SelectMany(d => d.Endpoints)
            .OfType<RouteEndpoint>()
            .Single(re => string.Equals(re.RoutePattern.RawText, "/metrics", StringComparison.OrdinalIgnoreCase));

        if (port.HasValue)
        {
            var hostMeta = endpoint.Metadata.GetMetadata<IHostMetadata>();
            hostMeta.Should().NotBeNull();
            hostMeta!.Hosts.Should().Contain($"*:{port.Value}");
        }

        if (!string.IsNullOrWhiteSpace(policy))
        {
            var authData = endpoint.Metadata.GetOrderedMetadata<IAuthorizeData>();
            authData.Should().Contain(d => string.Equals(d.Policy, policy, StringComparison.Ordinal));
        }
    }

    [Fact]
    public void AddPlatformHost_InvokesConfigureMetricsHook()
    {
        var invoked = false;
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions { EnvironmentName = "Testing" });
        builder.AddPlatformHost("metrics-hook", profile =>
        {
            profile.IncludeFirebaseJwksHealthCheck = false;
            profile.EnableFastEndpoints = false;
            profile.ConfigureMetrics = _ => invoked = true;
        });

        using var app = builder.Build();
        invoked.Should().BeTrue();
    }
}
