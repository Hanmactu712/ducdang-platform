using System.Diagnostics;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;
using DucDang.Platform.Hosting.Hosting;

namespace DucDang.Platform.Hosting.Tests.Composition;

/// <summary>
/// Verifies baseline platform HTTP middleware overhead stays within the <c>&lt;= 15 ms</c> p95 budget.
/// </summary>
/// <remarks>
/// Part of the unified <c>DucDang.Platform</c> library.
/// </remarks>
public sealed class PipelineOverheadBenchmarkTests
{
    [Fact]
    public async Task MinimalHealthPipeline_P95Overhead_StaysUnder15Milliseconds()
    {
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions
        {
            EnvironmentName = Environments.Development
        });
        builder.WebHost.UseTestServer();
        builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Platform:ServiceName"] = "perf-probe",
            ["Firebase:ProjectId"] = "test-project",
            ["Authorization:AnonymousAllowList:0"] = "GET /health/probe"
        });

        builder.AddPlatformHost("perf-probe", profile =>
        {
            profile.HostRole = HostRole.WriteOnly;
            profile.EnableFastEndpoints = false;
            profile.ConfigureAdditionalEndpoints = app =>
            {
                app.MapGet("/health/probe", () => Results.Ok("ok")).AllowAnonymous();
            };
        });

        await using var app = builder.Build();
        app.UsePlatformHost();
        await app.StartAsync();

        var client = app.GetTestClient();
        // Warmup
        for (var i = 0; i < 10; i++)
        {
            (await client.GetAsync("/health/probe")).EnsureSuccessStatusCode();
        }

        var samples = new List<double>(100);
        for (var i = 0; i < 100; i++)
        {
            var sw = Stopwatch.StartNew();
            var resp = await client.GetAsync("/health/probe");
            sw.Stop();
            resp.EnsureSuccessStatusCode();
            samples.Add(sw.Elapsed.TotalMilliseconds);
        }

        samples.Sort();
        var p95 = samples[(int)Math.Ceiling(samples.Count * 0.95) - 1];
        p95.Should().BeLessThanOrEqualTo(15.0);
    }
}
