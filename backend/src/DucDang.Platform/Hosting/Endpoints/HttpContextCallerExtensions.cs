using System.Security.Claims;
using DucDang.Platform.Primitives.Application.Security;
using Microsoft.AspNetCore.Http;

namespace DucDang.Platform.Hosting.Endpoints;

/// <summary>
/// Resolves authenticated caller user identifiers uniformly from <see cref="ICurrentIdentity"/>
/// with safe claim fallbacks across ASP.NET Core HTTP endpoints.
/// </summary>
/// <remarks>
/// Part of the unified <c>DucDang.Platform</c> library.
/// </remarks>
public static class HttpContextCallerExtensions
{
    private static readonly string[] s_userIdClaimTypes =
    [
        ClaimTypes.NameIdentifier,
        "user_id",
        "sub"
    ];

    /// <summary>
    /// Attempts to resolve the authenticated caller's <see cref="Guid"/> user identifier from
    /// <paramref name="currentIdentity"/> or fallback HTTP identity claims.
    /// </summary>
    public static Guid? TryResolveUserId(this HttpContext? httpContext, ICurrentIdentity? currentIdentity = null) =>
        TryResolveUserId(httpContext, currentIdentity, out var userId) ? userId : null;

    /// <summary>
    /// Attempts to resolve the authenticated caller's non-empty <see cref="Guid"/> user identifier.
    /// </summary>
    public static bool TryResolveUserId(
        this HttpContext? httpContext,
        ICurrentIdentity? currentIdentity,
        out Guid userId)
    {
        if (currentIdentity?.UserId is Guid resolved && resolved != Guid.Empty)
        {
            userId = resolved;
            return true;
        }

        var principal = httpContext?.User;
        if (principal is not null)
        {
            foreach (var claimType in s_userIdClaimTypes)
            {
                var raw = principal.FindFirst(claimType)?.Value;
                if (!string.IsNullOrWhiteSpace(raw)
                    && Guid.TryParse(raw, out var parsed)
                    && parsed != Guid.Empty)
                {
                    userId = parsed;
                    return true;
                }
            }
        }

        userId = Guid.Empty;
        return false;
    }
}
