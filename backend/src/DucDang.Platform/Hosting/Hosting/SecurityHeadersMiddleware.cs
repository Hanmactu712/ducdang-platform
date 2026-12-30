using DucDang.Platform.Hosting.Configuration;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Hosting;

namespace DucDang.Platform.Hosting.Hosting;

/// <summary>
/// Emits standard HTTP security headers across all responses and provides a helper
/// for <see cref="KernelExceptionHandlerMiddleware"/> to re-apply them after <c>Response.Clear()</c>.
/// </summary>
/// <remarks>
/// Part of the unified <c>DucDang.Platform</c> library.
/// </remarks>
public sealed class SecurityHeadersMiddleware(
    RequestDelegate next,
    IHostEnvironment? environment = null)
{
    /// <summary>Invoke Async.</summary>
    /// <param name="context">context.</param>
    /// <returns>Operation result.</returns>
    public async Task InvokeAsync(HttpContext context)
    {
        ApplyHeaders(context, environment);
        context.Response.OnStarting(() =>
        {
            ApplyHeaders(context, environment);
            return Task.CompletedTask;
        });

        await next(context);
    }

    internal static void ApplyHeaders(HttpContext context, IHostEnvironment? environment)
    {
        var headers = context.Response.Headers;
        headers["X-Content-Type-Options"] = "nosniff";
        headers["X-Frame-Options"] = "DENY";
        headers["Referrer-Policy"] = "no-referrer";
        headers["Permissions-Policy"] = "geolocation=(), microphone=(), camera=()";

        var path = context.Request.Path.Value ?? string.Empty;
        var isDevSwaggerOrGraphQlUi = environment is not null
            && KernelSecretResolver.IsDevelopmentOrTest(environment)
            && (path.StartsWith("/swagger", StringComparison.OrdinalIgnoreCase)
                || path.StartsWith("/graphql", StringComparison.OrdinalIgnoreCase));

        if (!isDevSwaggerOrGraphQlUi)
        {
            headers["Content-Security-Policy"] = "default-src 'none'; frame-ancestors 'none'";
        }

        if ((environment is null || !KernelSecretResolver.IsDevelopmentOrTest(environment)) && context.Request.IsHttps)
        {
            headers["Strict-Transport-Security"] = "max-age=31536000; includeSubDomains";
        }
    }
}
