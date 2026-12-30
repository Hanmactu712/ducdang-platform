using System.Diagnostics;
using DucDang.Platform.Hosting.Observability;
using DucDang.Platform.Primitives.Common;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace DucDang.Platform.Hosting.Common;

/// <summary>
/// Uniformly translates domain/application <see cref="Result"/> failures and HTTP rejections
/// into RFC 7807 <see cref="ProblemDetails"/> payloads with machine-readable
/// <c>errorCode</c> and <c>correlationId</c> extensions (plus optional legacy <c>code</c> alias).
/// </summary>
/// <remarks>
/// Part of the unified <c>DucDang.Platform</c> library.
/// </remarks>
public static class ProblemDetailsExtensions
{
    private const string CorrelationItemKey = "CorrelationId";
    private const string CorrelationHeaderName = "X-Correlation-Id";
    private const string ErrorCodeExtensionKey = "errorCode";
    private const string LegacyCodeExtensionKey = "code";
    private const string CorrelationIdExtensionKey = "correlationId";
    private const string ErrorDataExtensionKey = "errorData";

    /// <summary>Resolves the request correlation ID from HttpContext, ambient CorrelationContext, or Activity.</summary>
    public static string? ResolveCorrelationId(HttpContext? httpContext)
    {
        if (httpContext?.Items.TryGetValue(CorrelationItemKey, out var itemValue) == true
            && itemValue is string itemCorrelationId
            && !string.IsNullOrWhiteSpace(itemCorrelationId))
        {
            return itemCorrelationId;
        }

        var headerCorrelationId = httpContext?.Request.Headers[CorrelationHeaderName].FirstOrDefault();
        if (!string.IsNullOrWhiteSpace(headerCorrelationId))
        {
            return headerCorrelationId;
        }

        if (!string.IsNullOrWhiteSpace(CorrelationContext.CurrentId))
        {
            return CorrelationContext.CurrentId;
        }

        if (!string.IsNullOrWhiteSpace(Activity.Current?.Id))
        {
            return Activity.Current.Id;
        }

        return string.IsNullOrWhiteSpace(httpContext?.TraceIdentifier)
            ? null
            : httpContext.TraceIdentifier;
    }

    /// <summary>Maps an application error code suffix to a deterministic HTTP status code.</summary>
    public static int MapStatusCode(
        string? errorCode,
        int defaultStatusCode = StatusCodes.Status400BadRequest)
    {
        if (string.IsNullOrWhiteSpace(errorCode))
        {
            return defaultStatusCode;
        }

        if (errorCode.EndsWith(".rate_limit_exceeded", StringComparison.OrdinalIgnoreCase))
        {
            return StatusCodes.Status429TooManyRequests;
        }

        if (errorCode.EndsWith(".permanent_account_required", StringComparison.OrdinalIgnoreCase)
            || errorCode.EndsWith(".token_identity_mismatch", StringComparison.OrdinalIgnoreCase)
            || errorCode.EndsWith(".forbidden_bind", StringComparison.OrdinalIgnoreCase)
            || errorCode.EndsWith(".forbidden", StringComparison.OrdinalIgnoreCase))
        {
            return StatusCodes.Status403Forbidden;
        }

        if (errorCode.EndsWith(".referrer_already_set", StringComparison.OrdinalIgnoreCase)
            || errorCode.EndsWith(".referral_cycle_detected", StringComparison.OrdinalIgnoreCase)
            || errorCode.EndsWith(".credential_already_in_use", StringComparison.OrdinalIgnoreCase)
            || errorCode.EndsWith(".already_exists", StringComparison.OrdinalIgnoreCase)
            || errorCode.EndsWith(".conflict", StringComparison.OrdinalIgnoreCase))
        {
            return StatusCodes.Status409Conflict;
        }

        if (errorCode.EndsWith(".not_found", StringComparison.OrdinalIgnoreCase)
            || errorCode.EndsWith(".wallet_not_found", StringComparison.OrdinalIgnoreCase)
            || errorCode.EndsWith(".hold_not_found", StringComparison.OrdinalIgnoreCase))
        {
            return StatusCodes.Status404NotFound;
        }

        return defaultStatusCode;
    }

    /// <summary>Creates an RFC 7807 <see cref="ProblemDetails"/> instance for a machine-readable error code.</summary>
    public static ProblemDetails CreateProblemDetails(
        string errorCode,
        string? detail = null,
        int? statusCode = null,
        HttpContext? httpContext = null,
        string? title = null,
        object? errorData = null,
        IDictionary<string, object?>? extensions = null,
        string? legacyCodeAlias = null)
    {
        var resolvedStatus = statusCode ?? MapStatusCode(errorCode);
        var problem = new ProblemDetails
        {
            Status = resolvedStatus,
            Title = title ?? GetDefaultTitle(resolvedStatus),
            Detail = string.IsNullOrWhiteSpace(detail) ? errorCode : detail,
            Type = $"https://httpstatuses.io/{resolvedStatus}",
            Instance = httpContext?.Request.Path.HasValue == true
                ? httpContext.Request.Path.Value
                : null
        };

        problem.Extensions[ErrorCodeExtensionKey] = errorCode;
        if (!string.IsNullOrWhiteSpace(legacyCodeAlias))
        {
            problem.Extensions[LegacyCodeExtensionKey] = legacyCodeAlias;
        }

        var correlationId = ResolveCorrelationId(httpContext);
        if (!string.IsNullOrWhiteSpace(correlationId))
        {
            problem.Extensions[CorrelationIdExtensionKey] = correlationId;
        }

        if (errorData is not null)
        {
            problem.Extensions[ErrorDataExtensionKey] = errorData;
        }

        if (extensions is not null)
        {
            foreach (var (key, value) in extensions)
            {
                if (!string.IsNullOrWhiteSpace(key))
                {
                    problem.Extensions[key] = value;
                }
            }
        }

        return problem;
    }

    /// <summary>Converts a failed <see cref="Result"/> into an RFC 7807 <see cref="ProblemDetails"/> payload.</summary>
    public static ProblemDetails ToProblemDetails(
        this Result result,
        HttpContext? httpContext = null,
        int? statusCode = null,
        string? detail = null,
        string? title = null)
    {
        if (result.IsSuccess)
        {
            throw new InvalidOperationException("Cannot convert a successful Result to ProblemDetails.");
        }

        return CreateProblemDetails(
            result.Error ?? "request.failed",
            detail,
            statusCode,
            httpContext,
            title,
            result.ErrorData);
    }

    /// <summary>Converts a failed <see cref="Result{T}"/> into an RFC 7807 <see cref="ProblemDetails"/> payload.</summary>
    public static ProblemDetails ToProblemDetails<T>(
        this Result<T> result,
        HttpContext? httpContext = null,
        int? statusCode = null,
        string? detail = null,
        string? title = null)
    {
        if (result.IsSuccess)
        {
            throw new InvalidOperationException("Cannot convert a successful Result to ProblemDetails.");
        }

        return CreateProblemDetails(
            result.Error ?? "request.failed",
            detail,
            statusCode,
            httpContext,
            title,
            result.ErrorData);
    }

    /// <summary>Converts a failed <see cref="Result"/> into a Minimal API / FastEndpoints RFC 7807 <see cref="IResult"/>.</summary>
    public static IResult ToProblemResult(
        this Result result,
        HttpContext? httpContext = null,
        int? statusCode = null,
        string? detail = null,
        string? title = null) =>
        Results.Problem(result.ToProblemDetails(httpContext, statusCode, detail, title));

    /// <summary>Converts a failed <see cref="Result{T}"/> into a Minimal API / FastEndpoints RFC 7807 <see cref="IResult"/>.</summary>
    public static IResult ToProblemResult<T>(
        this Result<T> result,
        HttpContext? httpContext = null,
        int? statusCode = null,
        string? detail = null,
        string? title = null) =>
        Results.Problem(result.ToProblemDetails(httpContext, statusCode, detail, title));

    /// <summary>Writes a failed <see cref="Result"/> directly as an RFC 7807 <c>application/problem+json</c> response.</summary>
    public static Task WriteResultError(
        this HttpContext httpContext,
        Result result,
        int? statusCode = null,
        string? detail = null,
        string? title = null,
        string? legacyCodeAlias = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(httpContext);
        ArgumentNullException.ThrowIfNull(result);
        if (result.IsSuccess)
        {
            throw new InvalidOperationException("Cannot write an error response for a successful Result.");
        }

        return WriteFailureProblemCoreAsync(
            httpContext,
            result.Error ?? "request.failed",
            result.ErrorData,
            statusCode,
            detail,
            title,
            legacyCodeAlias,
            cancellationToken);
    }

    /// <summary>Writes a failed <see cref="Result{T}"/> directly as an RFC 7807 <c>application/problem+json</c> response.</summary>
    public static Task WriteResultError<T>(
        this HttpContext httpContext,
        Result<T> result,
        int? statusCode = null,
        string? detail = null,
        string? title = null,
        string? legacyCodeAlias = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(httpContext);
        ArgumentNullException.ThrowIfNull(result);
        if (result.IsSuccess)
        {
            throw new InvalidOperationException("Cannot write an error response for a successful Result.");
        }

        return WriteFailureProblemCoreAsync(
            httpContext,
            result.Error ?? "request.failed",
            result.ErrorData,
            statusCode,
            detail,
            title,
            legacyCodeAlias,
            cancellationToken);
    }

    /// <summary>Writes an RFC 7807 <see cref="ProblemDetails"/> JSON response directly onto <see cref="HttpContext.Response"/>.</summary>
    public static Task WriteProblemDetailsAsync(
        this HttpContext httpContext,
        string errorCode,
        string? detail = null,
        int? statusCode = null,
        string? title = null,
        IDictionary<string, object?>? extensions = null,
        string? legacyCodeAlias = null,
        CancellationToken cancellationToken = default) =>
        WriteProblemCoreAsync(
            httpContext,
            CreateProblemDetails(
                errorCode,
                detail,
                statusCode,
                httpContext,
                title,
                errorData: null,
                extensions: extensions,
                legacyCodeAlias: legacyCodeAlias),
            cancellationToken);

    private static Task WriteFailureProblemCoreAsync(
        HttpContext httpContext,
        string errorCode,
        object? errorData,
        int? statusCode,
        string? detail,
        string? title,
        string? legacyCodeAlias,
        CancellationToken cancellationToken) =>
        WriteProblemCoreAsync(
            httpContext,
            CreateProblemDetails(
                errorCode,
                detail,
                statusCode,
                httpContext,
                title,
                errorData: errorData,
                legacyCodeAlias: legacyCodeAlias),
            cancellationToken);

    private static async Task WriteProblemCoreAsync(
        HttpContext httpContext,
        ProblemDetails problem,
        CancellationToken cancellationToken)
    {
        httpContext.Response.StatusCode = problem.Status ?? StatusCodes.Status400BadRequest;
        await httpContext.Response.WriteAsJsonAsync(
            problem,
            options: null,
            contentType: "application/problem+json",
            cancellationToken: cancellationToken).ConfigureAwait(false);
    }

    private static string GetDefaultTitle(int statusCode) => statusCode switch
    {
        StatusCodes.Status400BadRequest => "Bad Request",
        StatusCodes.Status401Unauthorized => "Unauthorized",
        StatusCodes.Status403Forbidden => "Forbidden",
        StatusCodes.Status404NotFound => "Not Found",
        StatusCodes.Status409Conflict => "Conflict",
        StatusCodes.Status413PayloadTooLarge => "Payload Too Large",
        StatusCodes.Status429TooManyRequests => "Too Many Requests",
        StatusCodes.Status500InternalServerError => "Internal Server Error",
        _ => "Request Error"
    };
}
