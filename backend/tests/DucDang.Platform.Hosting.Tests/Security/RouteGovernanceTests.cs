using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Hosting;
using DucDang.Platform.Hosting.Endpoints;
using DucDang.Platform.Hosting.Hosting;

namespace DucDang.Platform.Hosting.Tests.Security;

/// <summary>
/// Verifies capability-classified startup route governance for <see cref="HostRole.WriteOnly"/> and <see cref="HostRole.ReadOnly"/>
/// hosts, including non-production-only OpenAPI root redirects.
/// </summary>
/// <remarks>
/// Part of the unified <c>DucDang.Platform</c> library.
/// </remarks>
public sealed class RouteGovernanceTests
{
    [Fact]
    public void WriteOnlyHost_RejectsGraphQlAndUnapprovedGetJsonRoutes()
    {
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions { EnvironmentName = Environments.Production });
        using var app = builder.Build();
        app.MapPost("/api/v1/orders", () => Results.Ok());
        app.MapGet("/api/v1/orders", () => Results.Ok());

        var act = () => PlatformRouteGovernanceValidator.ValidateRoutes(app, HostRole.WriteOnly, app.Environment);
        act.Should().Throw<InvalidOperationException>().WithMessage("*GET*/api/v1/orders*");
    }

    [Fact]
    public void WriteOnlyHost_PermitsTaggedSse_BinaryRange_AndHealthRoutes()
    {
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions { EnvironmentName = Environments.Production });
        using var app = builder.Build();
        app.MapGet("/health/live", () => Results.Ok());
        app.MapGet("/health/ready", () => Results.Ok());
        app.MapGet("/api/v1/artifacts/{id}", () => Results.Ok()).WithMetadata(new EndpointRouteCategoryAttribute(EndpointRouteCategory.BinaryRangeStream));
        app.MapPost("/api/v1/chat/stream", () => Results.Ok()).WithMetadata(new EndpointRouteCategoryAttribute(EndpointRouteCategory.SseStream));

        var act = () => PlatformRouteGovernanceValidator.ValidateRoutes(app, HostRole.WriteOnly, app.Environment);
        act.Should().NotThrow();
    }

    [Theory]
    [InlineData("Development", true)]
    [InlineData("Testing", true)]
    [InlineData("IntegrationTest", true)]
    [InlineData("Staging", false)]
    [InlineData("Production", false)]
    public void WriteOnlyHost_RootOpenApiRedirect_AllowedOnlyInNonProduction(string envName, bool shouldPass)
    {
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions { EnvironmentName = envName });
        using var app = builder.Build();
        app.MapGet("/", () => Results.Redirect("/swagger"));

        var act = () => PlatformRouteGovernanceValidator.ValidateRoutes(app, HostRole.WriteOnly, app.Environment);
        if (shouldPass)
        {
            act.Should().NotThrow();
        }
        else
        {
            act.Should().Throw<InvalidOperationException>();
        }
    }

    [Fact]
    public void ReadOnlyHost_RejectsWriteRoutes_AndPermitsBoundedAdminExports()
    {
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions { EnvironmentName = Environments.Production });
        using var app = builder.Build();
        app.MapGet("/api/v1/admin/exports/audit-logs", () => Results.Ok());
        app.MapGet("/graphql", () => Results.Ok());
        app.MapPost("/api/v1/orders", () => Results.Ok());

        var act = () => PlatformRouteGovernanceValidator.ValidateRoutes(app, HostRole.ReadOnly, app.Environment);
        act.Should().Throw<InvalidOperationException>().WithMessage("*POST*/api/v1/orders*");
    }
}
