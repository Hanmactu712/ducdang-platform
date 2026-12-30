using DucDang.Platform.Hosting.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Hosting;

namespace DucDang.Platform.Hosting.Endpoints;

/// <summary>
/// Categorizes specialized endpoints permitted on write-only or read-only hosts under route governance.
/// </summary>
/// <remarks>
/// Part of the unified <c>DucDang.Platform</c> library.
/// </remarks>
public enum EndpointRouteCategory
{
    /// <summary>Standard mutation or query endpoint.</summary>
    Standard = 0,

    /// <summary>Server-Sent Events streaming endpoint permitted on write-only hosts.</summary>
    SseStream = 1,

    /// <summary>Binary byte-range streaming endpoint permitted on write-only hosts.</summary>
    BinaryRangeStream = 2,

    /// <summary>Retired <c>410 Gone</c> compliance stub.</summary>
    RetiredComplianceStub = 3,

    /// <summary>Bounded administrative export endpoint permitted on read-only hosts.</summary>
    BoundedAdminExport = 4,

    /// <summary>Cookie-auth antiforgery token bootstrap endpoint.</summary>
    AntiforgeryBootstrap = 5
}

/// <summary>
/// Declares the <see cref="EndpointRouteCategory"/> for startup route-governance verification.
/// </summary>
/// <remarks>
/// Part of the unified <c>DucDang.Platform</c> library.
/// </remarks>
[AttributeUsage(AttributeTargets.Class | AttributeTargets.Method, AllowMultiple = false, Inherited = true)]
public sealed class EndpointRouteCategoryAttribute : Attribute
{
    /// <summary>Assigned endpoint route category.</summary>
    public EndpointRouteCategory Category { get; }

    /// <summary>Initializes the route category attribute.</summary>
    /// <param name="category">Route capability classification.</param>
    public EndpointRouteCategoryAttribute(EndpointRouteCategory category)
    {
        Category = category;
    }
}

/// <summary>
/// Startup route-governance validator enforcing strict CQRS write-only vs read-only endpoint boundaries (Constitution B3).
/// </summary>
/// <remarks>
/// Write-only hosts forbid GraphQL and unapproved <c>GET</c>/<c>HEAD</c> JSON query routes;
/// non-production root OpenAPI redirects (<c>GET /</c>) are allowed strictly in Development/Testing/IntegrationTest.
/// Read-only hosts forbid REST write/webhook/SSE command routes.
/// </remarks>
public static class PlatformRouteGovernanceValidator
{
    private static readonly string[] s_writeMethods = [HttpMethods.Post, HttpMethods.Put, HttpMethods.Patch, HttpMethods.Delete];

    /// <summary>Validates all registered route endpoints against <paramref name="hostRole"/>.</summary>
    /// <param name="endpoints">Endpoint route builder.</param>
    /// <param name="hostRole">Host CQRS role.</param>
    /// <param name="environment">Hosting environment.</param>
    /// <exception cref="InvalidOperationException">Thrown when one or more routes violate <paramref name="hostRole"/>.</exception>
    public static void ValidateRoutes(IEndpointRouteBuilder endpoints, HostRole hostRole, IHostEnvironment environment)
    {
        ArgumentNullException.ThrowIfNull(endpoints);
        ArgumentNullException.ThrowIfNull(environment);
        if (hostRole == HostRole.Combined)
        {
            return;
        }

        var isNonProd = environment.IsDevelopment()
            || string.Equals(environment.EnvironmentName, "Testing", StringComparison.OrdinalIgnoreCase)
            || string.Equals(environment.EnvironmentName, "IntegrationTest", StringComparison.OrdinalIgnoreCase);

        var violations = new List<string>();
        foreach (var route in endpoints.DataSources.SelectMany(d => d.Endpoints).OfType<RouteEndpoint>())
        {
            var rawPath = route.RoutePattern.RawText ?? string.Empty;
            var path = rawPath.StartsWith('/') ? rawPath : "/" + rawPath;
            var methods = route.Metadata.GetMetadata<IHttpMethodMetadata>()?.HttpMethods ?? [];
            var category = route.Metadata.GetMetadata<EndpointRouteCategoryAttribute>()?.Category ?? EndpointRouteCategory.Standard;

            if (IsHealthOrMetricsOrDevOpenApi(path, isNonProd))
            {
                continue;
            }

            if (hostRole == HostRole.WriteOnly)
            {
                if (path.StartsWith("/graphql", StringComparison.OrdinalIgnoreCase))
                {
                    violations.Add($"WriteOnly host forbids GraphQL route '{path}'.");
                    continue;
                }

                var isGetOrHead = methods.Count == 0 || methods.Any(m => HttpMethods.IsGet(m) || HttpMethods.IsHead(m));
                if (!isGetOrHead)
                {
                    continue;
                }

                // Non-production root OpenAPI redirect is allowed strictly outside Staging/Production.
                if (string.Equals(path, "/", StringComparison.Ordinal) && isNonProd)
                {
                    continue;
                }

                if (category is EndpointRouteCategory.SseStream
                    or EndpointRouteCategory.BinaryRangeStream
                    or EndpointRouteCategory.RetiredComplianceStub
                    or EndpointRouteCategory.AntiforgeryBootstrap)
                {
                    continue;
                }

                violations.Add($"WriteOnly host forbids unapproved read route '{string.Join(",", methods)} {path}'.");
            }
            else if (hostRole == HostRole.ReadOnly)
            {
                if (path.StartsWith("/graphql", StringComparison.OrdinalIgnoreCase)
                    || path.StartsWith("/api/v1/admin/exports/", StringComparison.OrdinalIgnoreCase)
                    || category == EndpointRouteCategory.BoundedAdminExport)
                {
                    continue;
                }

                if (methods.Any(m => s_writeMethods.Contains(m, StringComparer.OrdinalIgnoreCase))
                    || category == EndpointRouteCategory.SseStream)
                {
                    violations.Add($"ReadOnly host forbids write/webhook/SSE route '{string.Join(",", methods)} {path}'.");
                }
            }
        }

        if (violations.Count > 0)
        {
            throw new InvalidOperationException(
                "PlatformRouteGovernanceValidator detected forbidden routes:" + Environment.NewLine + string.Join(Environment.NewLine, violations));
        }
    }

    private static bool IsHealthOrMetricsOrDevOpenApi(string path, bool isNonProd) =>
        string.Equals(path, "/health/live", StringComparison.OrdinalIgnoreCase)
        || string.Equals(path, "/health/ready", StringComparison.OrdinalIgnoreCase)
        || string.Equals(path, "/metrics", StringComparison.OrdinalIgnoreCase)
        || (isNonProd && (path.StartsWith("/swagger", StringComparison.OrdinalIgnoreCase)
                          || path.StartsWith("/openapi", StringComparison.OrdinalIgnoreCase)));
}
