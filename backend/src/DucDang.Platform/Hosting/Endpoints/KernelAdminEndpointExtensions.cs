using DucDang.Platform.Hosting.Common;
using DucDang.Platform.Primitives.Application.Admin;
using DucDang.Platform.Primitives.Application.Security;
using DucDang.Platform.Primitives.Common;
using DucDang.Platform.Hosting.Configuration;
using DucDang.Platform.Hosting.Exports;
using DucDang.Platform.Hosting.Security;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace DucDang.Platform.Hosting.Endpoints;

/// <summary>
/// Maps domain-scoped runtime configuration and bounded observation export endpoints onto any
/// <see cref="IEndpointRouteBuilder"/>, isolating DI resolution by <c>serviceName</c> and URL
/// routing by <c>routePrefix</c> for Dual-Mode hosts (BR-053-07).
/// </summary>
/// <remarks>
/// Part of the unified <c>DucDang.Platform</c> library.
/// </remarks>
public static class KernelAdminEndpointExtensions
{
    /// <summary>Map Kernel Admin Config Endpoints.</summary>
    /// <param name="endpoints">endpoints.</param>
    /// <param name="serviceName">service Name.</param>
    /// <param name="routePrefix">route Prefix.</param>
    /// <returns>Operation result.</returns>
    public static IEndpointRouteBuilder MapKernelAdminConfigEndpoints<TCatalog>(
        this IEndpointRouteBuilder endpoints,
        string serviceName,
        string routePrefix = "/api/v1/admin")
        where TCatalog : class, IRuntimeConfigCatalog
    {
        ArgumentNullException.ThrowIfNull(endpoints);
        ArgumentException.ThrowIfNullOrWhiteSpace(serviceName);

        var normalizedPrefix = NormalizePrefix(routePrefix);
        var group = endpoints.MapGroup(normalizedPrefix)
            .RequireAuthorization(KernelAuthPolicies.Administrator)
            .WithTags("Admin");

        var sanitizedName = SanitizeOperationSegment(serviceName);

        group.MapPut("/config/{sectionKey}", async (
            HttpContext httpContext,
            string sectionKey,
            CancellationToken ct) =>
        {
            var body = await TryReadBodyAsync<UpdateRuntimeConfigHttpRequest>(httpContext, ct).ConfigureAwait(false);
            var mutationService = ResolveKeyedOrDefault<RuntimeConfigMutationService>(httpContext.RequestServices, serviceName);
            var currentIdentity = httpContext.RequestServices.GetRequiredService<ICurrentIdentity>();
            var configuration = httpContext.RequestServices.GetRequiredService<IConfiguration>();

            await AdminRuntimeConfigEndpointHelper.HandleUpdateAsync(
                httpContext,
                sectionKey,
                body,
                mutationService,
                currentIdentity,
                configuration,
                ct).ConfigureAwait(false);
        })
        .WithName($"AdminConfigUpdate_{sanitizedName}")
        .Accepts<UpdateRuntimeConfigHttpRequest>("application/json")
        .Produces<ServiceConfigSectionDto>(StatusCodes.Status200OK)
        .Produces(StatusCodes.Status401Unauthorized)
        .Produces(StatusCodes.Status403Forbidden)
        .Produces(StatusCodes.Status404NotFound)
        .Produces(StatusCodes.Status409Conflict)
        .Produces(StatusCodes.Status422UnprocessableEntity);

        group.MapPost("/config/{sectionKey}/reset", async (
            HttpContext httpContext,
            string sectionKey,
            CancellationToken ct) =>
        {
            var body = await TryReadBodyAsync<ResetRuntimeConfigHttpRequest>(httpContext, ct).ConfigureAwait(false);
            var mutationService = ResolveKeyedOrDefault<RuntimeConfigMutationService>(httpContext.RequestServices, serviceName);
            var currentIdentity = httpContext.RequestServices.GetRequiredService<ICurrentIdentity>();
            var configuration = httpContext.RequestServices.GetRequiredService<IConfiguration>();

            await AdminRuntimeConfigEndpointHelper.HandleResetAsync(
                httpContext,
                sectionKey,
                body,
                mutationService,
                currentIdentity,
                configuration,
                ct).ConfigureAwait(false);
        })
        .WithName($"AdminConfigReset_{sanitizedName}")
        .Accepts<ResetRuntimeConfigHttpRequest>("application/json")
        .Produces<ServiceConfigSectionDto>(StatusCodes.Status200OK)
        .Produces(StatusCodes.Status401Unauthorized)
        .Produces(StatusCodes.Status403Forbidden)
        .Produces(StatusCodes.Status404NotFound)
        .Produces(StatusCodes.Status409Conflict)
        .Produces(StatusCodes.Status422UnprocessableEntity);

        return endpoints;
    }

    /// <summary>Map Kernel Admin Observation Endpoints.</summary>
    /// <param name="endpoints">endpoints.</param>
    /// <param name="serviceName">service Name.</param>
    /// <param name="routePrefix">route Prefix.</param>
    /// <param name="includeActivityExport">include Activity Export.</param>
    /// <returns>Operation result.</returns>
    public static IEndpointRouteBuilder MapKernelAdminObservationEndpoints(
        this IEndpointRouteBuilder endpoints,
        string serviceName,
        string routePrefix = "/api/v1/admin",
        bool includeActivityExport = true)
    {
        ArgumentNullException.ThrowIfNull(endpoints);
        ArgumentException.ThrowIfNullOrWhiteSpace(serviceName);

        var normalizedPrefix = NormalizePrefix(routePrefix);
        var group = endpoints.MapGroup(normalizedPrefix)
            .RequireAuthorization(KernelAuthPolicies.Administrator)
            .WithTags("Admin");

        var sanitizedName = SanitizeOperationSegment(serviceName);

        group.MapGet("/exports/audit-logs", async (
            HttpContext httpContext,
            CancellationToken ct) =>
        {
            if (!TryParseRequiredWindow(httpContext, out var fromUtc, out var toUtc))
            {
                await httpContext.WriteProblemDetailsAsync(
                    "VALIDATION_FAILED",
                    detail: "Query parameters 'fromUtc' and 'toUtc' must be valid ISO-8601 timestamps.",
                    statusCode: StatusCodes.Status400BadRequest,
                    cancellationToken: ct).ConfigureAwait(false);
                return;
            }

            var format = httpContext.Request.Query["format"].FirstOrDefault() ?? "csv";
            var correlationIdFilter = httpContext.Request.Query["correlationId"].FirstOrDefault();
            var actionFilter = httpContext.Request.Query["action"].FirstOrDefault();
            var corr = ProblemDetailsExtensions.ResolveCorrelationId(httpContext) ?? Guid.NewGuid().ToString("N");

            var source = ResolveKeyedOrDefault<IKernelAdminObservationSource>(httpContext.RequestServices, serviceName);
            var exporter = ResolveKeyedOrDefault<BoundedAdminExportWriter>(httpContext.RequestServices, serviceName);
            var currentIdentity = httpContext.RequestServices.GetService<ICurrentIdentity>();

            var (matchedCount, rows) = await source
                .PrepareAuditExportAsync(fromUtc, toUtc, correlationIdFilter, actionFilter, ct)
                .ConfigureAwait(false);

            async IAsyncEnumerable<AdminAuditEntryDto> StreamDtos()
            {
                await foreach (var entry in rows.WithCancellation(ct))
                {
                    yield return AdminAuditEntryDto.FromEntity(entry);
                }
            }

            await exporter.WriteAsync(
                httpContext,
                new BoundedExportRequest(
                    serviceName,
                    "audit-logs",
                    format,
                    fromUtc,
                    toUtc,
                    httpContext.TryResolveUserId(currentIdentity) ?? Guid.Empty,
                    corr,
                    $"corr={correlationIdFilter ?? "*"};action={actionFilter ?? "*"}"),
                matchedCount,
                StreamDtos(),
                AdminObservationExportColumns.AuditLogColumns,
                AdminObservationExportColumns.AuditCsvSelector,
                ct).ConfigureAwait(false);
        })
        .WithName($"AdminExportAuditLogs_{sanitizedName}")
        .Produces(StatusCodes.Status200OK)
        .Produces(StatusCodes.Status401Unauthorized)
        .Produces(StatusCodes.Status403Forbidden);

        if (includeActivityExport)
        {
            group.MapGet("/exports/activity-logs", async (
                HttpContext httpContext,
                CancellationToken ct) =>
            {
                if (!TryParseRequiredWindow(httpContext, out var fromUtc, out var toUtc))
                {
                    await httpContext.WriteProblemDetailsAsync(
                        "VALIDATION_FAILED",
                        detail: "Query parameters 'fromUtc' and 'toUtc' must be valid ISO-8601 timestamps.",
                        statusCode: StatusCodes.Status400BadRequest,
                        cancellationToken: ct).ConfigureAwait(false);
                    return;
                }

                var format = httpContext.Request.Query["format"].FirstOrDefault() ?? "csv";
                var rawUserId = httpContext.Request.Query["userId"].FirstOrDefault();
                Guid? userId = Guid.TryParse(rawUserId, out var parsedUid) ? parsedUid : null;
                var correlationIdFilter = httpContext.Request.Query["correlationId"].FirstOrDefault();
                var corr = ProblemDetailsExtensions.ResolveCorrelationId(httpContext) ?? Guid.NewGuid().ToString("N");

                var source = ResolveKeyedOrDefault<IKernelAdminObservationSource>(httpContext.RequestServices, serviceName);
                var exporter = ResolveKeyedOrDefault<BoundedAdminExportWriter>(httpContext.RequestServices, serviceName);
                var currentIdentity = httpContext.RequestServices.GetService<ICurrentIdentity>();

                var (matchedCount, rows) = await source
                    .PrepareActivityExportAsync(fromUtc, toUtc, userId, correlationIdFilter, ct)
                    .ConfigureAwait(false);

                await exporter.WriteAsync(
                    httpContext,
                    new BoundedExportRequest(
                        serviceName,
                        "activity-logs",
                        format,
                        fromUtc,
                        toUtc,
                        httpContext.TryResolveUserId(currentIdentity) ?? Guid.Empty,
                        corr,
                        $"userId={userId?.ToString() ?? "*"};corr={correlationIdFilter ?? "*"}"),
                    matchedCount,
                    rows,
                    AdminObservationExportColumns.ActivityLogColumns,
                    AdminObservationExportColumns.ActivityCsvSelector,
                    ct).ConfigureAwait(false);
            })
            .WithName($"AdminExportActivityLogs_{sanitizedName}")
            .Produces(StatusCodes.Status200OK)
            .Produces(StatusCodes.Status401Unauthorized)
            .Produces(StatusCodes.Status403Forbidden);
        }

        return endpoints;
    }

    private static string NormalizePrefix(string routePrefix)
    {
        if (string.IsNullOrWhiteSpace(routePrefix))
        {
            return "/api/v1/admin";
        }

        var trimmed = routePrefix.Trim().TrimEnd('/');
        return trimmed.StartsWith('/') ? trimmed : $"/{trimmed}";
    }

    private static string SanitizeOperationSegment(string serviceName) =>
        new(serviceName.Where(char.IsLetterOrDigit).ToArray());

    private static T ResolveKeyedOrDefault<T>(IServiceProvider services, string serviceName)
        where T : notnull =>
        services.GetKeyedService<T>(serviceName) ?? services.GetRequiredService<T>();

    private static async Task<T?> TryReadBodyAsync<T>(HttpContext httpContext, CancellationToken ct)
        where T : class
    {
        try
        {
            return await httpContext.Request.ReadFromJsonAsync<T>(cancellationToken: ct).ConfigureAwait(false);
        }
        catch
        {
            return null;
        }
    }

    private static bool TryParseRequiredWindow(
        HttpContext httpContext,
        out DateTimeOffset fromUtc,
        out DateTimeOffset toUtc)
    {
        var fromRaw = httpContext.Request.Query["fromUtc"].FirstOrDefault();
        var toRaw = httpContext.Request.Query["toUtc"].FirstOrDefault();

        var okFrom = DateTimeOffset.TryParse(fromRaw, System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.RoundtripKind, out fromUtc);
        var okTo = DateTimeOffset.TryParse(toRaw, System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.RoundtripKind, out toUtc);
        return okFrom && okTo;
    }
}
