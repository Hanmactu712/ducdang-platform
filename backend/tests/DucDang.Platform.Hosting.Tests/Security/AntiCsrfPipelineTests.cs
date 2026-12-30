using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;
using DucDang.Platform.Hosting.Security;

namespace DucDang.Platform.Hosting.Tests.Security;

/// <summary>
/// Verifies dual-token anti-CSRF enforcement, <c>AuthenticationCookieNames</c> filtering for stateless Bearer exemptions,
/// signature-verified webhook bypass, and <c>410 Gone</c> <see cref="RetiredComplianceStubAttribute"/> exemption.
/// </summary>
/// <remarks>
/// Part of the unified <c>DucDang.Platform</c> library.
/// </remarks>
public sealed class AntiCsrfPipelineTests
{
    [Fact]
    public async Task CookieAuthenticatedPost_WithoutCsrfToken_Returns403CsrfValidationFailed()
    {
        var opts = new AntiCsrfOptions
        {
            AuthenticationCookieNames = ["__Host-session"],
            SecretCookieName = "__Host-csrf-secret",
            HeaderName = "X-CSRF-Token"
        };

        var ctx = new DefaultHttpContext();
        ctx.Request.Method = HttpMethods.Post;
        ctx.Request.Path = "/api/v1/orders";
        ctx.Request.Headers.Cookie = "__Host-session=abc123";
        ctx.Response.Body = new MemoryStream();

        var called = false;
        var mw = new PlatformAntiCsrfMiddleware(_ => { called = true; return Task.CompletedTask; }, opts);
        await mw.InvokeAsync(ctx);

        called.Should().BeFalse();
        ctx.Response.StatusCode.Should().Be(StatusCodes.Status403Forbidden);
        ctx.Response.Body.Seek(0, SeekOrigin.Begin);
        var body = await new StreamReader(ctx.Response.Body).ReadToEndAsync();
        body.Should().Contain("CSRF_VALIDATION_FAILED");
    }

    [Fact]
    public async Task StatelessBearerWithBenignCookie_BypassesAntiCsrf()
    {
        var opts = new AntiCsrfOptions
        {
            AuthenticationCookieNames = ["__Host-session"]
        };

        var ctx = new DefaultHttpContext();
        ctx.Request.Method = HttpMethods.Post;
        ctx.Request.Path = "/api/v1/orders";
        ctx.Request.Headers.Authorization = "Bearer valid.jwt.token";
        ctx.Request.Headers.Cookie = "theme=dark; lang=vi";

        var called = false;
        var mw = new PlatformAntiCsrfMiddleware(_ => { called = true; return Task.CompletedTask; }, opts);
        await mw.InvokeAsync(ctx);

        called.Should().BeTrue();
    }

    [Fact]
    public async Task CookieAuthenticatedPost_WithMatchingDualToken_Succeeds()
    {
        var opts = new AntiCsrfOptions
        {
            AuthenticationCookieNames = ["__Host-session"],
            SecretCookieName = "__Host-csrf-secret",
            HeaderName = "X-CSRF-Token"
        };
        var secret = PlatformAntiCsrfMiddleware.GenerateSecret();
        var token = PlatformAntiCsrfMiddleware.ComputeRequestToken(secret, "hmac-key-for-tests-32-bytes-long!");

        var ctx = new DefaultHttpContext();
        ctx.Request.Method = HttpMethods.Post;
        ctx.Request.Path = "/api/v1/orders";
        ctx.Request.Headers.Cookie = $"__Host-session=s1; {opts.SecretCookieName}={secret}";
        ctx.Request.Headers[opts.HeaderName] = token;
        ctx.Request.Headers.Origin = "https://app.example.com";
        ctx.Request.Scheme = "https";
        ctx.Request.Host = new HostString("app.example.com");

        var called = false;
        var mw = new PlatformAntiCsrfMiddleware(_ => { called = true; return Task.CompletedTask; }, opts, "hmac-key-for-tests-32-bytes-long!");
        await mw.InvokeAsync(ctx);

        called.Should().BeTrue();
    }

    [Fact]
    public async Task RetiredComplianceStub_FormPost_BypassesAntiCsrf()
    {
        var opts = new AntiCsrfOptions
        {
            AuthenticationCookieNames = ["__Host-session"]
        };
        var endpoint = new Endpoint(_ => Task.CompletedTask, new EndpointMetadataCollection(new RetiredComplianceStubAttribute()), "retired");

        var ctx = new DefaultHttpContext();
        ctx.SetEndpoint(endpoint);
        ctx.Request.Method = HttpMethods.Post;
        ctx.Request.ContentType = "application/x-www-form-urlencoded";
        ctx.Request.Headers.Cookie = "__Host-session=s1";

        var called = false;
        var mw = new PlatformAntiCsrfMiddleware(_ => { called = true; return Task.CompletedTask; }, opts);
        await mw.InvokeAsync(ctx);

        called.Should().BeTrue();
    }

    [Fact]
    public async Task WebhookEndpoint_BypassesAntiCsrf()
    {
        var opts = new AntiCsrfOptions { AuthenticationCookieNames = ["__Host-session"] };
        var ctx = new DefaultHttpContext();
        ctx.Request.Method = HttpMethods.Post;
        ctx.Request.Path = "/api/v1/webhooks/einvoice/viettel";
        ctx.Request.Headers.Cookie = "__Host-session=s1";

        var called = false;
        var mw = new PlatformAntiCsrfMiddleware(_ => { called = true; return Task.CompletedTask; }, opts);
        await mw.InvokeAsync(ctx);

        called.Should().BeTrue();
    }
}
