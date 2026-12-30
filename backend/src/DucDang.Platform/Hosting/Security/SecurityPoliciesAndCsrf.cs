using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using DucDang.Platform.Hosting.Observability;
using DucDang.Platform.Primitives.Common;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace DucDang.Platform.Hosting.Security;

/// <summary>
/// Marks a retired <c>410 Gone</c> compliance stub endpoint so anti-CSRF bypasses form-encoded requests without issuing tokens.
/// </summary>
/// <remarks>
/// Part of the unified <c>DucDang.Platform</c> library.
/// </remarks>
[AttributeUsage(AttributeTargets.Class | AttributeTargets.Method, AllowMultiple = false, Inherited = true)]
public sealed class RetiredComplianceStubAttribute : Attribute
{
}

/// <summary>
/// Dual-token anti-CSRF configuration bound from <c>Security:AntiCsrf</c>.
/// </summary>
/// <remarks>
/// Configuration section: <c>Security:AntiCsrf</c>.
/// Stateless <c>Authorization: Bearer</c> requests carrying zero cookies listed in <see cref="AuthenticationCookieNames"/> bypass anti-CSRF checks.
/// </remarks>
public sealed class AntiCsrfOptions
{
    /// <summary>Configuration section name (<c>Security:AntiCsrf</c>).</summary>
    public const string SectionName = "Security:AntiCsrf";

    /// <summary>Explicit cookie names representing ambient session/authentication credentials.</summary>
    public string[] AuthenticationCookieNames { get; set; } = [];

    /// <summary>Request header carrying the JavaScript-readable antiforgery token.</summary>
    public string HeaderName { get; set; } = "X-CSRF-Token";

    /// <summary>HttpOnly Secure secret cookie paired with <see cref="HeaderName"/>.</summary>
    public string SecretCookieName { get; set; } = "__Host-csrf-secret";

    /// <summary>Readable request-token cookie name surfaced during cookie-auth bootstrap.</summary>
    public string RequestCookieName { get; set; } = "csrf-token";

    /// <summary>Opt-in bootstrap endpoint path mapped strictly when cookie/session auth is enabled.</summary>
    public string BootstrapEndpointPath { get; set; } = "/api/v1/security/csrf-token";

    /// <summary>Webhook path prefixes exempt from anti-CSRF (verified via constant-time HMAC instead).</summary>
    public string[] WebhookPathPrefixes { get; set; } = ["/api/v1/webhooks/", "/api/v1/billing/webhooks/"];
}

/// <summary>
/// Dual-token cryptographic anti-CSRF guard executing after Step 9 (<c>RateLimiter</c>) at entry of Step 10.
/// </summary>
/// <remarks>
/// Enforces <c>X-CSRF-Token</c> paired with <see cref="AntiCsrfOptions.SecretCookieName"/> and <c>Origin</c>/<c>Sec-Fetch-Site</c>
/// strictly on state-changing requests relying on ambient auth cookies or HTML form posts.
/// Exempts stateless Bearer-only requests, signature-verified webhooks, and <see cref="RetiredComplianceStubAttribute"/> endpoints.
/// Failure emits RFC 7807 <c>403 Forbidden</c> with <c>errorCode: "CSRF_VALIDATION_FAILED"</c>.
/// </remarks>
public sealed class PlatformAntiCsrfMiddleware
{
    private static readonly HashSet<string> s_safeMethods = new(StringComparer.OrdinalIgnoreCase)
    {
        HttpMethods.Get, HttpMethods.Head, HttpMethods.Options, HttpMethods.Trace
    };

    private static readonly JsonSerializerOptions s_jsonOptions = new(JsonSerializerDefaults.Web);

    private readonly RequestDelegate _next;
    private readonly AntiCsrfOptions _options;
    private readonly byte[] _hmacKey;

    /// <summary>Initializes the middleware with options and an optional signing key (ephemeral CSPRNG key generated if omitted).</summary>
    /// <param name="next">Next pipeline delegate.</param>
    /// <param name="options">Anti-CSRF configuration.</param>
    /// <param name="signingKey">Optional UTF-8 HMAC signing key (use versioned secret key ring in production).</param>
    public PlatformAntiCsrfMiddleware(RequestDelegate next, AntiCsrfOptions options, string? signingKey = null)
    {
        ArgumentNullException.ThrowIfNull(next);
        ArgumentNullException.ThrowIfNull(options);
        _next = next;
        _options = options;
        _hmacKey = string.IsNullOrWhiteSpace(signingKey)
            ? RandomNumberGenerator.GetBytes(32)
            : Encoding.UTF8.GetBytes(signingKey);
    }

    /// <summary>Generates a cryptographically random antiforgery secret cookie value.</summary>
    /// <returns>URL-safe base64 256-bit secret string.</returns>
    public static string GenerateSecret() =>
        Convert.ToBase64String(RandomNumberGenerator.GetBytes(32))
            .TrimEnd('=').Replace('+', '-').Replace('/', '_');

    /// <summary>Computes the paired HMAC-SHA256 request token for <paramref name="secret"/>.</summary>
    /// <param name="secret">Secret cookie value.</param>
    /// <param name="signingKey">Server HMAC signing key.</param>
    /// <returns>URL-safe base64 request token.</returns>
    public static string ComputeRequestToken(string secret, string signingKey)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(secret);
        ArgumentException.ThrowIfNullOrWhiteSpace(signingKey);
        return ComputeRequestTokenBytes(secret, Encoding.UTF8.GetBytes(signingKey));
    }

    /// <summary>Evaluates anti-CSRF checks on state-changing cookie/form requests.</summary>
    /// <param name="context">Active HTTP context.</param>
    /// <returns>Task completing when allowed or after writing RFC 7807 <c>403</c>.</returns>
    public async Task InvokeAsync(HttpContext context)
    {
        ArgumentNullException.ThrowIfNull(context);

        if (s_safeMethods.Contains(context.Request.Method))
        {
            await _next(context).ConfigureAwait(false);
            return;
        }

        // Retired 410 Gone compliance stubs never enforce CSRF or issue tokens.
        if (context.GetEndpoint()?.Metadata.GetMetadata<RetiredComplianceStubAttribute>() is not null)
        {
            await _next(context).ConfigureAwait(false);
            return;
        }

        var path = context.Request.Path.Value ?? string.Empty;
        if (_options.WebhookPathPrefixes.Any(p => path.StartsWith(p, StringComparison.OrdinalIgnoreCase)))
        {
            await _next(context).ConfigureAwait(false);
            return;
        }

        var hasAuthCookie = _options.AuthenticationCookieNames.Any(name =>
            !string.IsNullOrWhiteSpace(name) && context.Request.Cookies.ContainsKey(name));
        var isFormPost = context.Request.ContentType?.StartsWith("application/x-www-form-urlencoded", StringComparison.OrdinalIgnoreCase) == true
            || context.Request.ContentType?.StartsWith("multipart/form-data", StringComparison.OrdinalIgnoreCase) == true;
        var hasBearerHeader = context.Request.Headers.Authorization.Any(h =>
            h?.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase) == true);

        // Stateless Authorization: Bearer carrying zero authentication cookies bypasses anti-CSRF.
        if (hasBearerHeader && !hasAuthCookie)
        {
            await _next(context).ConfigureAwait(false);
            return;
        }

        if (!hasAuthCookie && !isFormPost)
        {
            await _next(context).ConfigureAwait(false);
            return;
        }

        if (!ValidateOriginAndFetchSite(context.Request))
        {
            await WriteCsrfForbiddenAsync(context).ConfigureAwait(false);
            return;
        }

        var secretCookie = context.Request.Cookies[_options.SecretCookieName];
        var headerToken = context.Request.Headers[_options.HeaderName].FirstOrDefault();
        if (string.IsNullOrWhiteSpace(secretCookie) || string.IsNullOrWhiteSpace(headerToken))
        {
            await WriteCsrfForbiddenAsync(context).ConfigureAwait(false);
            return;
        }

        var expectedToken = ComputeRequestTokenBytes(secretCookie, _hmacKey);
        var valid = CryptographicOperations.FixedTimeEquals(
            Encoding.UTF8.GetBytes(expectedToken),
            Encoding.UTF8.GetBytes(headerToken));

        if (!valid)
        {
            await WriteCsrfForbiddenAsync(context).ConfigureAwait(false);
            return;
        }

        await _next(context).ConfigureAwait(false);
    }

    private static bool ValidateOriginAndFetchSite(HttpRequest request)
    {
        var fetchSite = request.Headers["Sec-Fetch-Site"].FirstOrDefault();
        if (!string.IsNullOrWhiteSpace(fetchSite)
            && !string.Equals(fetchSite, "same-origin", StringComparison.OrdinalIgnoreCase)
            && !string.Equals(fetchSite, "same-site", StringComparison.OrdinalIgnoreCase)
            && !string.Equals(fetchSite, "none", StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        var origin = request.Headers.Origin.FirstOrDefault();
        if (!string.IsNullOrWhiteSpace(origin))
        {
            if (!Uri.TryCreate(origin, UriKind.Absolute, out var originUri))
            {
                return false;
            }

            if (request.Host.HasValue
                && !string.Equals(originUri.Authority, request.Host.Value, StringComparison.OrdinalIgnoreCase))
            {
                return false;
            }
        }

        return true;
    }

    private static string ComputeRequestTokenBytes(string secret, byte[] key)
    {
        var mac = HMACSHA256.HashData(key, Encoding.UTF8.GetBytes(secret));
        return Convert.ToBase64String(mac).TrimEnd('=').Replace('+', '-').Replace('/', '_');
    }

    private static async Task WriteCsrfForbiddenAsync(HttpContext context)
    {
        context.Response.StatusCode = StatusCodes.Status403Forbidden;
        context.Response.ContentType = "application/problem+json";
        var problem = new ProblemDetails
        {
            Status = StatusCodes.Status403Forbidden,
            Title = "Forbidden",
            Detail = "Anti-CSRF token validation failed."
        };
        problem.Extensions["errorCode"] = PlatformErrorCodes.CsrfValidationFailed;
        problem.Extensions["correlationId"] = context.Items[CorrelationContext.ItemKey]?.ToString() ?? string.Empty;
        await context.Response.WriteAsync(JsonSerializer.Serialize(problem, s_jsonOptions), context.RequestAborted).ConfigureAwait(false);
    }
}
