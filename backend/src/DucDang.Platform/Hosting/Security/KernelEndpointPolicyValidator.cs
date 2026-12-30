using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Hosting;

namespace DucDang.Platform.Hosting.Security;

/// <summary>
/// Startup guard inspecting all registered <see cref="RouteEndpoint"/>s and failing startup if any endpoint
/// lacks an explicit named authorization policy, a registered custom authentication scheme, or an explicit
/// documented entry in <see cref="KernelAuthorizationOptions.AnonymousAllowList"/>.
/// </summary>
/// <remarks>
/// Part of the unified <c>DucDang.Platform</c> library.
/// </remarks>
public static class KernelEndpointPolicyValidator
{
    private static readonly string[] s_builtInHealthRoutes = ["/health/live", "/health/ready"];

    /// <summary>
    /// Validates every route endpoint registered in <paramref name="endpoints"/>.
    /// Throws <see cref="InvalidOperationException"/> if any endpoint has bare <c>[Authorize]</c> (<c>Policy == null</c>)
    /// or is anonymous without an entry in <see cref="KernelAuthorizationOptions.AnonymousAllowList"/>.
    /// </summary>
    public static void ValidateAllEndpointsHavePolicy(
        IEndpointRouteBuilder endpoints,
        KernelAuthorizationOptions options,
        IHostEnvironment environment)
    {
        ArgumentNullException.ThrowIfNull(endpoints);
        ArgumentNullException.ThrowIfNull(options);
        ArgumentNullException.ThrowIfNull(environment);

        var allowList = options.AnonymousAllowList
            .Where(x => !string.IsNullOrWhiteSpace(x))
            .Select(x => x.Trim())
            .ToArray();

        var customSchemes = new HashSet<string>(
            options.CustomAuthSchemes.Where(x => !string.IsNullOrWhiteSpace(x)).Select(x => x.Trim()),
            StringComparer.OrdinalIgnoreCase);

        var violations = new List<string>();

        foreach (var dataSource in endpoints.DataSources)
        {
            foreach (var endpoint in dataSource.Endpoints.OfType<RouteEndpoint>())
            {
                var rawPattern = endpoint.RoutePattern.RawText ?? string.Empty;
                var normalizedPath = rawPattern.StartsWith('/') ? rawPattern : "/" + rawPattern;

                if (IsBuiltInExemptRoute(normalizedPath, environment))
                {
                    continue;
                }

                var methods = endpoint.Metadata
                    .GetMetadata<IHttpMethodMetadata>()?
                    .HttpMethods ?? [];

                var allowAnon = endpoint.Metadata.GetMetadata<IAllowAnonymous>() is not null;
                var authDataList = endpoint.Metadata.GetOrderedMetadata<IAuthorizeData>();
                var policyMetadata = endpoint.Metadata.GetOrderedMetadata<AuthorizationPolicy>();

                if (allowAnon)
                {
                    if (!IsInAnonymousAllowList(normalizedPath, methods, allowList))
                    {
                        violations.Add(
                            $"Endpoint '{FormatMethods(methods)} {normalizedPath}' uses AllowAnonymous without a matching entry in Authorization:AnonymousAllowList.");
                    }

                    continue;
                }

                if (authDataList.Count == 0 && policyMetadata.Count == 0)
                {
                    violations.Add(
                        $"Endpoint '{FormatMethods(methods)} {normalizedPath}' has neither an explicit authorization policy nor an AnonymousAllowList entry.");
                    continue;
                }

                var hasNamedPolicy = authDataList.Any(a => !string.IsNullOrWhiteSpace(a.Policy));
                var hasRegisteredCustomScheme =
                    authDataList.Any(a =>
                        !string.IsNullOrWhiteSpace(a.AuthenticationSchemes)
                        && a.AuthenticationSchemes
                            .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                            .Any(customSchemes.Contains))
                    || policyMetadata.Any(p => p.AuthenticationSchemes.Any(customSchemes.Contains));

                if (!hasNamedPolicy && !hasRegisteredCustomScheme)
                {
                    violations.Add(
                        $"Endpoint '{FormatMethods(methods)} {normalizedPath}' uses bare [Authorize] (Policy == null) without a named Kernel policy or registered CustomAuthScheme.");
                }
            }
        }

        if (violations.Count > 0)
        {
            throw new InvalidOperationException(
                "KernelEndpointPolicyValidator detected endpoints without explicit authorization policy or documented anonymous allow-list entry:" +
                Environment.NewLine +
                string.Join(Environment.NewLine, violations));
        }
    }

    private static bool IsBuiltInExemptRoute(string normalizedPath, IHostEnvironment environment)
    {
        if (s_builtInHealthRoutes.Any(h => string.Equals(normalizedPath, h, StringComparison.OrdinalIgnoreCase)))
        {
            return true;
        }

        if (!environment.IsProduction()
            && (normalizedPath.StartsWith("/swagger", StringComparison.OrdinalIgnoreCase)
                || normalizedPath.StartsWith("/openapi", StringComparison.OrdinalIgnoreCase)))
        {
            return true;
        }

        return false;
    }

    private static bool IsInAnonymousAllowList(
        string normalizedPath,
        IReadOnlyList<string> methods,
        string[] allowList)
    {
        foreach (var entry in allowList)
        {
            var parts = entry.Split(' ', 2, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
            if (parts.Length == 2)
            {
                var entryMethod = parts[0];
                var entryPath = parts[1].StartsWith('/') ? parts[1] : "/" + parts[1];
                var pathMatches = PathsMatch(normalizedPath, entryPath);
                var methodMatches = methods.Count == 0 || methods.Contains(entryMethod, StringComparer.OrdinalIgnoreCase);
                if (pathMatches && methodMatches)
                {
                    return true;
                }
            }
            else if (parts.Length == 1)
            {
                var entryPath = parts[0].StartsWith('/') ? parts[0] : "/" + parts[0];
                if (PathsMatch(normalizedPath, entryPath))
                {
                    return true;
                }
            }
        }

        return false;
    }

    private static bool PathsMatch(string routePath, string allowListPath) =>
        string.Equals(routePath, allowListPath, StringComparison.OrdinalIgnoreCase)
        || string.Equals(StripRouteConstraints(routePath), StripRouteConstraints(allowListPath), StringComparison.OrdinalIgnoreCase);

    private static string StripRouteConstraints(string path)
    {
        // Normalize "{orderId:guid}" -> "{orderId}" so config allow-list entries can omit constraints
        var result = new System.Text.StringBuilder(path.Length);
        var inBrace = false;
        var skipUntilCloseBrace = false;
        foreach (var ch in path)
        {
            if (ch == '{')
            {
                inBrace = true;
                skipUntilCloseBrace = false;
                result.Append(ch);
            }
            else if (ch == '}')
            {
                inBrace = false;
                skipUntilCloseBrace = false;
                result.Append(ch);
            }
            else if (inBrace && ch == ':')
            {
                skipUntilCloseBrace = true;
            }
            else if (!skipUntilCloseBrace)
            {
                result.Append(ch);
            }
        }

        return result.ToString();
    }

    private static string FormatMethods(IReadOnlyList<string> methods) =>
        methods.Count == 0 ? "*" : string.Join(",", methods);
}
