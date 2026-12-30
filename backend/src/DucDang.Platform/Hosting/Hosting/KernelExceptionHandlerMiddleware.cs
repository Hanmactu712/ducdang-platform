using DucDang.Platform.Hosting.Common;
using DucDang.Platform.Hosting.Observability;
using DucDang.Platform.Primitives.Common;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Primitives;

namespace DucDang.Platform.Hosting.Hosting;

/// <summary>
/// Global exception and empty <c>401</c>/<c>403</c> RFC 7807 Problem Details middleware.
/// Re-applies <c>X-Correlation-Id</c>, security headers, and active CORS headers after <c>Response.Clear()</c>,
/// while preserving already-started responses, FastEndpoints <c>400</c> validation payloads, and custom non-<c>401</c>/<c>403</c> challenges.
/// </summary>
/// <remarks>
/// Part of the unified <c>DucDang.Platform</c> library.
/// </remarks>
public sealed class KernelExceptionHandlerMiddleware(
    RequestDelegate next,
    ILogger<KernelExceptionHandlerMiddleware> logger,
    IOptions<PlatformHostOptions>? hostOptions = null,
    IOptions<KernelBodySizeErrorCodeOptions>? bodySizeErrorCodes = null,
    IHostEnvironment? environment = null)
{
    private readonly PlatformHostOptions _hostOptions = hostOptions?.Value ?? new PlatformHostOptions();
    private readonly KernelBodySizeErrorCodeOptions _bodySizeErrorCodes = bodySizeErrorCodes?.Value ?? new KernelBodySizeErrorCodeOptions();

    /// <summary>Invoke Async.</summary>
    /// <param name="context">context.</param>
    /// <returns>Operation result.</returns>
    public async Task InvokeAsync(HttpContext context)
    {
        try
        {
            await next(context);

            if (!context.Response.HasStarted
                && (context.Response.StatusCode == StatusCodes.Status401Unauthorized
                    || context.Response.StatusCode == StatusCodes.Status403Forbidden)
                && string.IsNullOrEmpty(context.Response.ContentType)
                && (context.Response.ContentLength is null or 0))
            {
                var status = context.Response.StatusCode;
                var errorCode = status == StatusCodes.Status401Unauthorized
                    ? PlatformErrorCodes.Unauthorized
                    : PlatformErrorCodes.Forbidden;
                var detail = status == StatusCodes.Status401Unauthorized
                    ? "Authentication is required to access this resource."
                    : "You do not have permission to perform this action.";

                await WriteClearedProblemAsync(context, status, errorCode, detail);
            }
        }
        catch (RequestPayloadTooLargeException ex)
        {
            logger.LogWarning(
                "Request payload exceeded limit ({LimitBytes} bytes) on {Method} {Path}. CorrelationId={CorrelationId}",
                ex.LimitBytes,
                context.Request.Method,
                context.Request.Path.Value,
                ProblemDetailsExtensions.ResolveCorrelationId(context));

            if (!context.Response.HasStarted)
            {
                await WriteClearedProblemAsync(
                    context,
                    StatusCodes.Status413PayloadTooLarge,
                    ex.ErrorCode,
                    $"Request body exceeds the allowed limit of {ex.LimitBytes} bytes.");
            }
        }
        catch (BadHttpRequestException ex) when (ex.StatusCode == StatusCodes.Status413PayloadTooLarge)
        {
            var path = context.Request.Path.Value ?? "/";
            var errorCode = KernelBodySizeLimitMiddleware.ResolveErrorCode(path, _bodySizeErrorCodes);

            logger.LogWarning(
                "Kestrel request payload exceeded limit on {Method} {Path}. CorrelationId={CorrelationId}",
                context.Request.Method,
                path,
                ProblemDetailsExtensions.ResolveCorrelationId(context));

            if (!context.Response.HasStarted)
            {
                await WriteClearedProblemAsync(
                    context,
                    StatusCodes.Status413PayloadTooLarge,
                    errorCode,
                    "Request body exceeds the maximum allowed size.");
            }
        }
        catch (OperationCanceledException) when (context.RequestAborted.IsCancellationRequested)
        {
            logger.LogDebug(
                "Request aborted by client on {Method} {Path}. CorrelationId={CorrelationId}",
                context.Request.Method,
                context.Request.Path.Value,
                ProblemDetailsExtensions.ResolveCorrelationId(context));
        }
        catch (FluentValidation.ValidationException ex)
        {
            logger.LogWarning(
                "Request validation failed on {Method} {Path}. Errors={ErrorCount} CorrelationId={CorrelationId}",
                context.Request.Method,
                context.Request.Path.Value,
                ex.Errors.Count(),
                ProblemDetailsExtensions.ResolveCorrelationId(context));

            if (!context.Response.HasStarted)
            {
                await WriteClearedProblemAsync(
                    context,
                    StatusCodes.Status400BadRequest,
                    PlatformErrorCodes.ValidationFailed,
                    "One or more validation errors occurred.");
            }
        }
        catch (Exception ex)
        {
            logger.LogError(
                ex,
                "Unhandled exception on {Method} {Path}. CorrelationId={CorrelationId}",
                context.Request.Method,
                context.Request.Path.Value,
                ProblemDetailsExtensions.ResolveCorrelationId(context));

            if (!context.Response.HasStarted)
            {
                await WriteClearedProblemAsync(
                    context,
                    StatusCodes.Status500InternalServerError,
                    PlatformErrorCodes.InternalError,
                    "An unexpected error occurred.");
            }
        }
    }

    private async Task WriteClearedProblemAsync(
        HttpContext context,
        int statusCode,
        string errorCode,
        string detail)
    {
        var preservedHeaders = SnapshotCrossCuttingHeaders(context);

        context.Response.Clear();

        foreach (var (key, value) in preservedHeaders)
        {
            context.Response.Headers[key] = value;
        }

        var correlationId = ProblemDetailsExtensions.ResolveCorrelationId(context);
        if (!string.IsNullOrWhiteSpace(correlationId))
        {
            context.Response.Headers[CorrelationContext.HeaderName] = correlationId;
        }

        SecurityHeadersMiddleware.ApplyHeaders(context, environment);

        await context.WriteProblemDetailsAsync(
            errorCode: errorCode,
            detail: detail,
            statusCode: statusCode,
            cancellationToken: context.RequestAborted);
    }

    private static List<KeyValuePair<string, StringValues>> SnapshotCrossCuttingHeaders(HttpContext context)
    {
        var preserved = new List<KeyValuePair<string, StringValues>>();
        foreach (var header in context.Response.Headers)
        {
            if (header.Key.StartsWith("Access-Control-", StringComparison.OrdinalIgnoreCase)
                || string.Equals(header.Key, "Vary", StringComparison.OrdinalIgnoreCase)
                || string.Equals(header.Key, CorrelationContext.HeaderName, StringComparison.OrdinalIgnoreCase)
                || string.Equals(header.Key, "WWW-Authenticate", StringComparison.OrdinalIgnoreCase))
            {
                preserved.Add(header);
            }
        }

        return preserved;
    }
}
