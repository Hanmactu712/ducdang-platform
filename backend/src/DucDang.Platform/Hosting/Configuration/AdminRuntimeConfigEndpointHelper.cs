using DucDang.Platform.Hosting.Common;
using System.Text.Json;
using DucDang.Platform.Primitives.Application.Admin;
using DucDang.Platform.Primitives.Application.Security;
using DucDang.Platform.Primitives.Application.Sync;
using DucDang.Platform.Primitives.Common;
using DucDang.Platform.Hosting.Endpoints;
using DucDang.Platform.Hosting.Observability;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;

namespace DucDang.Platform.Hosting.Configuration;

/// <summary>
/// JSON payload for <c>PUT /api/v1/admin/config/{sectionKey}</c> (no route-colliding properties).
/// </summary>
public sealed record UpdateRuntimeConfigHttpRequest(
    long Version,
    string Reason,
    Dictionary<string, JsonElement>? Updates);

/// <summary>
/// JSON payload for <c>POST /api/v1/admin/config/{sectionKey}/reset</c> (no route-colliding properties).
/// </summary>
public sealed record ResetRuntimeConfigHttpRequest(
    string? FieldKey,
    long Version,
    string Reason);

/// <summary>
/// Shared REST adapter helper mapping <see cref="RuntimeConfigMutationService"/> results
/// to standardized HTTP responses and RFC 7807 ProblemDetails across all 5 microservices.
/// </summary>
/// <remarks>
/// Part of the unified <c>DucDang.Platform</c> library.
/// </remarks>
public static class AdminRuntimeConfigEndpointHelper
{
    /// <summary>Handle Update Async.</summary>
    /// <param name="httpContext">http Context.</param>
    /// <param name="sectionKey">section Key.</param>
    /// <param name="body">body.</param>
    /// <param name="mutationService">mutation Service.</param>
    /// <param name="currentIdentity">current Identity.</param>
    /// <param name="configuration">configuration.</param>
    /// <param name="ct">ct.</param>
    /// <returns>Operation result.</returns>
    public static Task<ServiceConfigSectionDto?> HandleUpdateAsync(
        HttpContext httpContext,
        string sectionKey,
        UpdateRuntimeConfigHttpRequest? body,
        RuntimeConfigMutationService mutationService,
        ICurrentIdentity currentIdentity,
        IConfiguration configuration,
        CancellationToken ct) =>
        ExecuteMutationAsync(
            httpContext,
            body,
            currentIdentity,
            (adminId, token) => mutationService.UpdateSectionAsync(
                sectionKey,
                body!.Version,
                body.Updates ?? new Dictionary<string, JsonElement>(),
                body.Reason,
                adminId,
                CorrelationContext.GetOrCreate(),
                configuration,
                token),
            ct);

    /// <summary>Handle Reset Async.</summary>
    /// <param name="httpContext">http Context.</param>
    /// <param name="sectionKey">section Key.</param>
    /// <param name="body">body.</param>
    /// <param name="mutationService">mutation Service.</param>
    /// <param name="currentIdentity">current Identity.</param>
    /// <param name="configuration">configuration.</param>
    /// <param name="ct">ct.</param>
    /// <returns>Operation result.</returns>
    public static Task<ServiceConfigSectionDto?> HandleResetAsync(
        HttpContext httpContext,
        string sectionKey,
        ResetRuntimeConfigHttpRequest? body,
        RuntimeConfigMutationService mutationService,
        ICurrentIdentity currentIdentity,
        IConfiguration configuration,
        CancellationToken ct) =>
        ExecuteMutationAsync(
            httpContext,
            body,
            currentIdentity,
            (adminId, token) => mutationService.ResetSectionAsync(
                sectionKey,
                body!.FieldKey,
                body.Version,
                body.Reason,
                adminId,
                CorrelationContext.GetOrCreate(),
                configuration,
                token),
            ct);

    private static async Task<ServiceConfigSectionDto?> ExecuteMutationAsync<TRequest>(
        HttpContext httpContext,
        TRequest? body,
        ICurrentIdentity currentIdentity,
        Func<Guid, CancellationToken, Task<Result<ServiceConfigSectionDto>>> execute,
        CancellationToken ct)
        where TRequest : class
    {
        if (!httpContext.TryResolveUserId(currentIdentity, out var adminId))
        {
            await httpContext.WriteProblemDetailsAsync(
                "auth.unauthorized",
                detail: "Authenticated administrator identity is required.",
                statusCode: StatusCodes.Status401Unauthorized,
                cancellationToken: ct).ConfigureAwait(false);
            return null;
        }

        if (body is null)
        {
            await httpContext.WriteProblemDetailsAsync(
                RuntimeConfigErrorCodes.ValidationFailed,
                detail: "Request body is required.",
                statusCode: StatusCodes.Status422UnprocessableEntity,
                cancellationToken: ct).ConfigureAwait(false);
            return null;
        }

        var result = await execute(adminId, ct).ConfigureAwait(false);
        return await WriteResultAsync(httpContext, result, ct).ConfigureAwait(false);
    }

    private static async Task<ServiceConfigSectionDto?> WriteResultAsync(
        HttpContext httpContext,
        Result<ServiceConfigSectionDto> result,
        CancellationToken ct)
    {
        if (result.IsSuccess && result.Value is not null)
        {
            if (result.Value.Version >= 1)
            {
                var wireOpts = (httpContext.RequestServices.GetService(typeof(Microsoft.Extensions.Options.IOptions<DucDang.Platform.Primitives.Application.Sync.PlatformWireConventionsOptions>)) as Microsoft.Extensions.Options.IOptions<DucDang.Platform.Primitives.Application.Sync.PlatformWireConventionsOptions>)?.Value;
                var syncHeader = !string.IsNullOrWhiteSpace(wireOpts?.SyncVersionHeader)
                    ? wireOpts.SyncVersionHeader
                    : "X-Sync-Version";
                httpContext.Response.Headers[syncHeader] =
                    $"config:{result.Value.ServiceName}.{result.Value.SectionKey}:{result.Value.Version}";
            }

            httpContext.Response.StatusCode = StatusCodes.Status200OK;
            await httpContext.Response.WriteAsJsonAsync(result.Value, ct).ConfigureAwait(false);
            return result.Value;
        }

        var errorCode = result.Error ?? RuntimeConfigErrorCodes.ValidationFailed;
        var statusCode = errorCode switch
        {
            RuntimeConfigErrorCodes.FieldNotManaged => StatusCodes.Status404NotFound,
            RuntimeConfigErrorCodes.ConcurrencyConflict => StatusCodes.Status409Conflict,
            _ => StatusCodes.Status422UnprocessableEntity
        };

        var detail = result.ErrorData as string ?? errorCode;
        var problem = ProblemDetailsExtensions.CreateProblemDetails(
            errorCode,
            detail: detail,
            statusCode: statusCode,
            httpContext: httpContext,
            errorData: result.ErrorData);

        httpContext.Response.StatusCode = statusCode;
        await httpContext.Response.WriteAsJsonAsync(
            problem,
            options: null,
            contentType: "application/problem+json",
            cancellationToken: ct).ConfigureAwait(false);

        return null;
    }
}
