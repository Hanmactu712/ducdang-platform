using System.Security.Claims;
using DucDang.Platform.Primitives.Application.Security;
using DucDang.Platform.Primitives.Common.Security;
using Microsoft.AspNetCore.Http;

namespace DucDang.Platform.Hosting.Security;

/// <summary>
/// Authoritative ambient identity implementation backed by <see cref="IHttpContextAccessor"/> or explicit <see cref="ClaimsPrincipal"/>.
/// Caches parsed Firebase claims per <see cref="HttpContext"/> request.
/// </summary>
/// <remarks>
/// Part of the unified <c>DucDang.Platform</c> library.
/// </remarks>
public sealed class CurrentIdentity : ICurrentIdentity
{
    private const string CachedClaimsItemKey = "Platform.CurrentIdentity.CachedClaims";
    private static readonly ClaimsPrincipal s_emptyPrincipal = new(new ClaimsIdentity());

    private static readonly HashSet<string> s_userAuthSchemes = new(StringComparer.OrdinalIgnoreCase)
    {
        "Bearer",
        "Firebase",
        "AuthenticationTypes.Federation",
        TestAuthenticationHandler.SchemeName
    };

    private readonly IHttpContextAccessor? _httpContextAccessor;
    private readonly ClaimsPrincipal? _explicitPrincipal;
    private ClaimsPrincipal? _cachedPrincipal;
    private FirebaseClaims? _cachedClaims;
    private bool _claimsResolved;

    /// <summary>Current Identity.</summary>
    /// <param name="httpContextAccessor">http Context Accessor.</param>
    public CurrentIdentity(IHttpContextAccessor? httpContextAccessor)
    {
        _httpContextAccessor = httpContextAccessor;
    }

    /// <summary>Current Identity.</summary>
    /// <param name="principal">principal.</param>
    public CurrentIdentity(ClaimsPrincipal principal)
    {
        _explicitPrincipal = principal ?? s_emptyPrincipal;
    }

    /// <inheritdoc />
    public ClaimsPrincipal Principal
    {
        get
        {
            if (_explicitPrincipal is not null)
            {
                return _explicitPrincipal;
            }

            return _httpContextAccessor?.HttpContext?.User ?? s_emptyPrincipal;
        }
    }

    /// <inheritdoc />
    public bool IsAuthenticated => Principal.Identity?.IsAuthenticated == true;

    /// <inheritdoc />
    public Guid? UserId
    {
        get
        {
            if (!IsAuthenticated)
            {
                return null;
            }

            var directUserId = Principal.FindFirst("user_id")?.Value;
            if (!string.IsNullOrEmpty(directUserId) && Guid.TryParse(directUserId, out var parsedGuid))
            {
                return parsedGuid;
            }

            var nameIdentifier = Principal.FindFirst(ClaimTypes.NameIdentifier)?.Value;
            if (!string.IsNullOrEmpty(nameIdentifier) && Guid.TryParse(nameIdentifier, out var parsedNameId))
            {
                return parsedNameId;
            }

            if (!IsUserScheme())
            {
                return null;
            }

            try
            {
                return GetCachedClaims(Principal)?.UserId;
            }
            catch
            {
                return null;
            }
        }
    }

    /// <inheritdoc />
    public string? FirebaseUid
    {
        get
        {
            if (!IsAuthenticated || !IsUserScheme())
            {
                return null;
            }

            var fbUid = Principal.FindFirst("firebase_uid")?.Value;
            if (!string.IsNullOrEmpty(fbUid))
            {
                return fbUid;
            }

            var sub = Principal.FindFirst("sub")?.Value;
            if (!string.IsNullOrEmpty(sub))
            {
                return sub;
            }

            try
            {
                var claims = GetCachedClaims(Principal);
                return string.IsNullOrEmpty(claims?.FirebaseUid) ? null : claims.FirebaseUid;
            }
            catch
            {
                return null;
            }
        }
    }

    /// <inheritdoc />
    public string? Email
    {
        get
        {
            if (!IsAuthenticated)
            {
                return null;
            }

            return Principal.FindFirst(ClaimTypes.Email)?.Value
                ?? Principal.FindFirst("email")?.Value;
        }
    }

    /// <inheritdoc />
    public bool EmailVerified
    {
        get
        {
            if (!IsAuthenticated || IsAnonymous)
            {
                return false;
            }

            return bool.TryParse(Principal.FindFirst("email_verified")?.Value, out var ev) && ev;
        }
    }

    /// <inheritdoc />
    public bool IsAnonymous
    {
        get
        {
            if (!IsAuthenticated)
            {
                return false;
            }

            var isAnonClaim = Principal.FindFirst("is_anonymous")?.Value;
            if (bool.TryParse(isAnonClaim, out var isAnon))
            {
                return isAnon;
            }

            try
            {
                return GetCachedClaims(Principal)?.IsAnonymous == true;
            }
            catch
            {
                return false;
            }
        }
    }

    private FirebaseClaims? GetCachedClaims(ClaimsPrincipal principal)
    {
        if (_claimsResolved && ReferenceEquals(_cachedPrincipal, principal))
        {
            return _cachedClaims;
        }

        var httpContext = _httpContextAccessor?.HttpContext;
        if (httpContext?.Items.TryGetValue(CachedClaimsItemKey, out var cachedObj) == true
            && cachedObj is ValueTuple<ClaimsPrincipal, FirebaseClaims?> entry
            && ReferenceEquals(entry.Item1, principal))
        {
            _cachedPrincipal = principal;
            _cachedClaims = entry.Item2;
            _claimsResolved = true;
            return _cachedClaims;
        }

        var resolved = FirebaseIdentityResolver.ExtractClaims(principal);
        _cachedPrincipal = principal;
        _cachedClaims = resolved;
        _claimsResolved = true;
        if (httpContext is not null)
        {
            httpContext.Items[CachedClaimsItemKey] = (principal, resolved);
        }

        return resolved;
    }

    /// <inheritdoc />
    public string? FindClaimValue(string claimType)
    {
        if (string.IsNullOrWhiteSpace(claimType))
        {
            return null;
        }

        return Principal.FindFirst(claimType)?.Value;
    }

    private bool IsUserScheme()
    {
        var authType = Principal.Identity?.AuthenticationType;
        return !string.IsNullOrWhiteSpace(authType) && s_userAuthSchemes.Contains(authType);
    }
}
