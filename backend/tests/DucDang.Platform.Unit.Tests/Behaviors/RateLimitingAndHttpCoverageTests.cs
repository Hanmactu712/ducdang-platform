using System.Net;
using System.Text;
using DucDang.Platform.Hosting.Endpoints;
using DucDang.Platform.Hosting.Hosting;
using DucDang.Platform.Hosting.Http;
using DucDang.Platform.Hosting.RateLimiting;
using DucDang.Platform.Primitives.Application.Security;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;
using NSubstitute;

namespace DucDang.Platform.Unit.Tests.Coverage;

public sealed class RateLimitingAndHttpCoverageTests
{
    [Fact]
    public async Task KernelRateLimiting_CoversPoliciesHealthExemptionAndRejection()
    {
        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["RateLimiting:DefaultPermitLimit"] = "1",
                ["RateLimiting:DefaultWindowSeconds"] = "60",
                ["RateLimiting:Policies:strict:Algorithm"] = "FixedWindow",
                ["RateLimiting:Policies:strict:PermitLimit"] = "1",
                ["RateLimiting:Policies:strict:WindowSeconds"] = "60",
                ["RateLimiting:Policies:sliding:Algorithm"] = "SlidingWindow",
                ["RateLimiting:Policies:sliding:PermitLimit"] = "2",
                ["RateLimiting:Policies:sliding:WindowSeconds"] = "60",
                ["RateLimiting:Policies:token:Algorithm"] = "TokenBucket",
                ["RateLimiting:Policies:token:PermitLimit"] = "2",
                ["RateLimiting:Policies:token:WindowSeconds"] = "60"
            })
            .Build();

        var builder = WebApplication.CreateBuilder(new WebApplicationOptions { EnvironmentName = "Testing" });
        builder.Configuration.AddConfiguration(config);
        builder.WebHost.UseSetting(Microsoft.AspNetCore.Hosting.WebHostDefaults.ServerUrlsKey, "http://127.0.0.1:0");
        builder.Services.AddKernelRateLimiting(builder.Configuration, rl =>
        {
            rl.AddCustomPartitionPolicy(
                "custom",
                ctx => System.Threading.RateLimiting.RateLimitPartition.GetFixedWindowLimiter(
                    ctx.Request.Headers["X-Key"].ToString(),
                    _ => new System.Threading.RateLimiting.FixedWindowRateLimiterOptions
                    {
                        PermitLimit = 1,
                        Window = TimeSpan.FromMinutes(1)
                    }),
                errorCodeOverride: "CUSTOM_LIMIT",
                legacyCodeAlias: "legacy_limit",
                applyToInternalCallers: true);
            rl.AddChainedPolicy(
                "chained",
                _ =>
                [
                    System.Threading.RateLimiting.RateLimitPartition.GetFixedWindowLimiter(
                        "user:1",
                        _ => new System.Threading.RateLimiting.FixedWindowRateLimiterOptions
                        {
                            PermitLimit = 1,
                            Window = TimeSpan.FromMinutes(1)
                        })
                ]);
        });

        await using var app = builder.Build();
        app.UseRateLimiter();
        app.MapGet("/health/live", () => "ok");
        app.MapGet("/api/general", () => "ok");
        app.MapGet("/api/strict", () => "ok").RequireRateLimiting("strict");
        app.MapGet("/api/sliding", () => "ok").RequireRateLimiting("sliding");
        app.MapGet("/api/token", () => "ok").RequireRateLimiting("token");
        app.MapGet("/api/custom", () => "ok").RequireRateLimiting("custom");
        app.MapGet("/api/chained", () => "ok").RequireRateLimiting("chained");

        await app.StartAsync();
        try
        {
            var baseUrl = app.Urls.First();
            using var http = new HttpClient { BaseAddress = new Uri(baseUrl) };
            (await http.GetAsync("/api/strict")).StatusCode.Should().Be(HttpStatusCode.OK);
            (await http.GetAsync("/api/strict")).StatusCode.Should().Be(HttpStatusCode.TooManyRequests);
            (await http.GetAsync("/api/sliding")).StatusCode.Should().Be(HttpStatusCode.OK);
            (await http.GetAsync("/api/token")).StatusCode.Should().Be(HttpStatusCode.OK);
            (await http.GetAsync("/api/custom")).StatusCode.Should().Be(HttpStatusCode.OK);
            (await http.GetAsync("/api/custom")).StatusCode.Should().Be(HttpStatusCode.TooManyRequests);
            (await http.GetAsync("/api/chained")).StatusCode.Should().Be(HttpStatusCode.OK);
            (await http.GetAsync("/api/chained")).StatusCode.Should().Be(HttpStatusCode.TooManyRequests);
        }
        finally
        {
            await app.StopAsync();
        }

        var validator = app.Services.GetRequiredService<IValidateOptions<KernelRateLimitingOptions>>();
        validator.Validate(null, new KernelRateLimitingOptions()).Succeeded.Should().BeTrue();
        validator.Validate(null, new KernelRateLimitingOptions { DefaultPermitLimit = 0, DefaultWindowSeconds = 0 }).Failed.Should().BeTrue();

        var sp = app.Services;
        var limiterOpts = sp.GetRequiredService<IOptions<RateLimiterOptions>>().Value;
        limiterOpts.GlobalLimiter.Should().NotBeNull();

        using var healthLease = await limiterOpts.GlobalLimiter!.AcquireAsync(MakeContext(sp, "/health/live"));
        healthLease.IsAcquired.Should().BeTrue();

        using var first = await limiterOpts.GlobalLimiter.AcquireAsync(MakeContext(sp, "/api/general"));
        first.IsAcquired.Should().BeTrue();
        using var second = await limiterOpts.GlobalLimiter.AcquireAsync(MakeContext(sp, "/api/general"));
        second.IsAcquired.Should().BeFalse();

        if (limiterOpts.OnRejected is not null)
        {
            var rejectedCtx = MakeContext(sp, "/api/general");
            await limiterOpts.OnRejected(new OnRejectedContext { HttpContext = rejectedCtx, Lease = second }, CancellationToken.None);
            rejectedCtx.Response.StatusCode.Should().Be(StatusCodes.Status429TooManyRequests);
        }
    }

    [Fact]
    public async Task KernelHttpClientExtensions_And_OptionsValidator_CoverBranches()
    {
        var prodEnv = Substitute.For<IHostEnvironment>();
        prodEnv.EnvironmentName.Returns(Environments.Production);
        var validator = new KernelHttpClientOptionsValidator(prodEnv);

        validator.Validate("demo", new KernelHttpClientOptions { BaseUrl = "https://api.example.com" }).Succeeded.Should().BeTrue();
        validator.Validate("demo", new KernelHttpClientOptions { BaseUrl = "http://localhost:5000" }).Succeeded.Should().BeTrue();
        validator.Validate("demo", new KernelHttpClientOptions { BaseUrl = "http://svc.internal" }).Succeeded.Should().BeTrue();
        validator.Validate("demo", new KernelHttpClientOptions
        {
            BaseUrl = "http://api.example.com",
            TimeoutSeconds = 0,
            MaxRetries = 99,
            InitialBackoffMs = 1,
            CircuitBreakerFailureRatio = 0.01,
            CircuitBreakerMinimumThroughput = 1,
            CircuitBreakerSamplingDurationSeconds = 1,
            CircuitBreakerBreakDurationSeconds = 1
        }).Failed.Should().BeTrue();
        validator.Validate("demo", new KernelHttpClientOptions { BaseUrl = "not-a-uri" }).Failed.Should().BeTrue();

        var cfg = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["HttpClients:ext:BaseUrl"] = "https://api.example.com",
                ["HttpClients:ext:TimeoutSeconds"] = "5"
            })
            .Build();

        var services = new ServiceCollection();
        services.AddLogging();
        services.AddSingleton(prodEnv);
        services.AddKernelHttpClient("ext", cfg, c => c.DefaultRequestHeaders.Add("X-Demo", "1"))
            .ConfigurePrimaryHttpMessageHandler(() => new OkHandler());
        services.AddKernelHttpClient<IDemoClient, DemoClient>("typed", cfg)
            .ConfigurePrimaryHttpMessageHandler(() => new OkHandler());

        await using var sp = services.BuildServiceProvider();
        var factory = sp.GetRequiredService<IHttpClientFactory>();
        var client = factory.CreateClient("ext");
        client.BaseAddress.Should().Be(new Uri("https://api.example.com"));
        (await client.GetAsync("/ping")).StatusCode.Should().Be(HttpStatusCode.OK);
        sp.GetRequiredService<IDemoClient>().Should().NotBeNull();
    }

    [Fact]
    public async Task KernelBodySizeLimitMiddleware_CoversNormalizationAndOverflow()
    {
        var monitor = Substitute.For<IOptionsMonitor<PlatformHostOptions>>();
        var opts = new PlatformHostOptions { DefaultMaxRequestBodyBytes = 10 };
        opts.RouteBodySizeLimits["/api/upload"] = 50;
        monitor.CurrentValue.Returns(opts);

        var errMonitor = Substitute.For<IOptionsMonitor<KernelBodySizeErrorCodeOptions>>();
        var errOpts = new KernelBodySizeErrorCodeOptions();
        errOpts.RouteErrorCodes["/api/upload"] = "UPLOAD_TOO_LARGE";
        errMonitor.CurrentValue.Returns(errOpts);

        var mw = new KernelBodySizeLimitMiddleware(async ctx =>
        {
            using var reader = new StreamReader(ctx.Request.Body);
            _ = await reader.ReadToEndAsync();
        }, monitor, errMonitor);

        var getCtx = new DefaultHttpContext();
        getCtx.Request.Method = HttpMethods.Get;
        getCtx.Request.ContentType = "application/json";
        getCtx.Request.Body = Stream.Null;
        await mw.InvokeAsync(getCtx);
        getCtx.Request.ContentType.Should().BeNull();

        var tooBigCtx = new DefaultHttpContext();
        tooBigCtx.Request.Method = HttpMethods.Post;
        tooBigCtx.Request.Path = "/api/data";
        tooBigCtx.Request.ContentLength = 99;
        var act = () => mw.InvokeAsync(tooBigCtx);
        await act.Should().ThrowAsync<RequestPayloadTooLargeException>();

        var streamTooBig = new DefaultHttpContext();
        streamTooBig.Request.Method = HttpMethods.Post;
        streamTooBig.Request.Path = "/api/data";
        streamTooBig.Request.Body = new MemoryStream(Encoding.UTF8.GetBytes("0123456789ABCDEF"));
        var act2 = () => mw.InvokeAsync(streamTooBig);
        await act2.Should().ThrowAsync<RequestPayloadTooLargeException>();

        var uploadOk = new DefaultHttpContext();
        uploadOk.Request.Method = HttpMethods.Post;
        uploadOk.Request.Path = "/api/upload/file";
        uploadOk.Request.Body = new MemoryStream(Encoding.UTF8.GetBytes("0123456789ABCDEF"));
        await mw.InvokeAsync(uploadOk);
    }

    private static DefaultHttpContext MakeContext(IServiceProvider sp, string path)
    {
        var ctx = new DefaultHttpContext { RequestServices = sp };
        ctx.Request.Path = path;
        ctx.Connection.RemoteIpAddress = IPAddress.Loopback;
        return ctx;
    }

    private sealed class OkHandler : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK));
    }

    private interface IDemoClient;
    private sealed class DemoClient(HttpClient http) : IDemoClient
    {
        public HttpClient Client => http;
    }
}
