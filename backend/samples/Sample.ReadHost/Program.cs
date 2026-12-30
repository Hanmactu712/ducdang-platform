using DucDang.Platform.Hosting.Hosting;
using DucDang.Platform.Read.GraphQL;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddPlatformReadGraphQl(g => g.AddQueryType<SampleReadQuery>());
builder.AddPlatformHost("sample-read", profile =>
{
    profile.HostRole = HostRole.ReadOnly;
    profile.EnableGraphQl = true;
    profile.ConfigureAdditionalEndpoints = app =>
    {
        app.MapGet("/health/live", () => Results.Ok(new { status = "ok" })).AllowAnonymous();
        app.MapGet("/health/ready", () => Results.Ok(new { status = "ready" })).AllowAnonymous();
        app.MapGraphQL("/graphql");
    };
});

var app = builder.Build();
app.UsePlatformHost();
await app.RunPlatformHostAsync(args);

/// <summary>Read-only GraphQL root query for the standalone CQRS reference sample.</summary>
/// <remarks>Reference GraphQL read host.</remarks>
public sealed class SampleReadQuery
{
    /// <summary>Returns the reference sample host identifier.</summary>
    /// <returns>Service identifier string.</returns>
    public string SampleService() => "sample-read";
}
