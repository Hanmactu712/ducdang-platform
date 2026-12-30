using System.IdentityModel.Tokens.Jwt;
using DucDang.Platform.Hosting.Security;
using DucDang.Platform.Primitives.Application.Security;
using DucDang.Platform.Primitives.Common.Security;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;

namespace DucDang.Platform.Hosting.Authentication;

/// <summary>
/// Local Firebase JWT token validator sharing the host's JWKS <see cref="IFirebaseJwksProvider"/>
/// and <see cref="TokenValidationParameters"/>.
/// Always enforces RS256 signature verification, issuer, audience, and lifetime in non-test environments.
/// </summary>
/// <remarks>
/// Part of the unified <c>DucDang.Platform</c> library.
/// </remarks>
public sealed class FirebaseTokenValidator : IFirebaseTokenValidator
{
    private readonly TokenValidationParameters? _parameters;
    private readonly ILogger<FirebaseTokenValidator>? _logger;
    private readonly IFirebaseJwksProvider? _jwksProvider;
    private readonly IOptionsMonitor<KernelFirebaseAuthOptions>? _firebaseOptions;
    private readonly bool _allowTestTokens;
    private readonly JwtSecurityTokenHandler _tokenHandler = new();

    /// <summary>Firebase Token Validator.</summary>
    /// <param name="parameters">parameters.</param>
    /// <param name="logger">logger.</param>
    /// <param name="environment">environment.</param>
    /// <param name="jwksProvider">jwks Provider.</param>
    /// <param name="testAuthMarker">test Auth Marker.</param>
    /// <param name="firebaseOptions">firebase Options.</param>
    public FirebaseTokenValidator(
        TokenValidationParameters? parameters = null,
        ILogger<FirebaseTokenValidator>? logger = null,
        IHostEnvironment? environment = null,
        IFirebaseJwksProvider? jwksProvider = null,
        KernelTestAuthMarker? testAuthMarker = null,
        IOptionsMonitor<KernelFirebaseAuthOptions>? firebaseOptions = null)
    {
        _parameters = parameters;
        _logger = logger;
        _jwksProvider = jwksProvider;
        _firebaseOptions = firebaseOptions;
        _allowTestTokens = KernelTestAuthMarker.IsEnabled(environment, testAuthMarker);
    }

    /// <summary>Validate Async.</summary>
    /// <param name="idToken">id Token.</param>
    /// <param name="ct">ct.</param>
    /// <returns>Operation result.</returns>
    public async Task<FirebaseClaims?> ValidateAsync(string idToken, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(idToken))
        {
            return null;
        }

        // Support fake/test tokens ONLY when in IntegrationTest/Testing AND AddKernelTestAuthentication() was called.
        if (_allowTestTokens)
        {
            var testClaims = TryParseTestToken(idToken);
            if (testClaims is not null)
            {
                return testClaims;
            }
        }

        if (!_tokenHandler.CanReadToken(idToken) || _parameters is null)
        {
            return null;
        }

        try
        {
            var validationParams = _parameters.Clone();
            var liveFb = _firebaseOptions?.CurrentValue;
            if (liveFb is not null && !string.IsNullOrWhiteSpace(liveFb.ProjectId))
            {
                validationParams.ValidAudience = liveFb.ProjectId;
                validationParams.ValidIssuer = liveFb.ResolveAuthority();
            }

            validationParams.ValidateIssuerSigningKey = true;
            validationParams.ValidAlgorithms = [SecurityAlgorithms.RsaSha256];
            validationParams.ValidateIssuer = true;
            validationParams.ValidateAudience = true;
            validationParams.ValidateLifetime = true;

            var hasPreconfiguredKeys = validationParams.IssuerSigningKey is not null
                || (validationParams.IssuerSigningKeys is not null && validationParams.IssuerSigningKeys.Any())
                || validationParams.IssuerSigningKeyResolver is not null
                || validationParams.ConfigurationManager is not null;

            if (!hasPreconfiguredKeys)
            {
                if (_jwksProvider is null)
                {
                    _logger?.LogWarning("FirebaseTokenValidator rejected JWT because no signing keys or JWKS provider are configured.");
                    return null;
                }

                var oidcConfig = await _jwksProvider.ConfigurationManager
                    .GetConfigurationAsync(ct)
                    .ConfigureAwait(false);

                if (oidcConfig?.SigningKeys is null || oidcConfig.SigningKeys.Count == 0)
                {
                    _logger?.LogWarning("FirebaseTokenValidator rejected JWT because JWKS returned zero signing keys.");
                    return null;
                }

                validationParams.IssuerSigningKeys = oidcConfig.SigningKeys;
            }

            var principal = _tokenHandler.ValidateToken(idToken, validationParams, out _);
            return FirebaseIdentityResolver.ExtractClaims(principal);
        }
        catch (Exception ex)
        {
            _logger?.LogWarning(ex, "Token validation failed for token: {Message}", ex.Message);
            return null;
        }
    }

    private static FirebaseClaims? TryParseTestToken(string idToken)
    {
        if (idToken.StartsWith("expired-", StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }

        string? uid = null;
        var isFakeAdminToken = false;
        if (idToken.StartsWith("fake-admin-token-", StringComparison.OrdinalIgnoreCase))
        {
            uid = idToken["fake-admin-token-".Length..];
            isFakeAdminToken = true;
        }
        else if (idToken.StartsWith("fake-token-", StringComparison.OrdinalIgnoreCase))
        {
            uid = idToken["fake-token-".Length..];
        }
        else if (idToken.StartsWith("anon-token-", StringComparison.OrdinalIgnoreCase))
        {
            var suffix = idToken["anon-token-".Length..];
            var anonUserId = Guid.TryParse(suffix, out var g) ? g : FirebaseIdentityResolver.ResolveUserId(idToken);
            return new FirebaseClaims(anonUserId, idToken, Email: null, IsAnonymous: true, EmailVerified: false);
        }
        else if (idToken.StartsWith("test-", StringComparison.OrdinalIgnoreCase))
        {
            uid = idToken;
            isFakeAdminToken = idToken.StartsWith("test-admin-", StringComparison.OrdinalIgnoreCase);
        }

        if (uid is null || string.IsNullOrWhiteSpace(uid))
        {
            return null;
        }

        var isAnon = uid.StartsWith("anon-", StringComparison.OrdinalIgnoreCase)
            || uid.EndsWith("-anon", StringComparison.OrdinalIgnoreCase)
            || idToken.Contains("-anon-", StringComparison.OrdinalIgnoreCase);

        var userId = Guid.TryParse(uid, out var parsedGuid)
            ? parsedGuid
            : uid.StartsWith("anon-", StringComparison.OrdinalIgnoreCase) && Guid.TryParse(uid["anon-".Length..], out var anonGuid)
                ? anonGuid
                : FirebaseIdentityResolver.ResolveUserId(uid);

        var email = isAnon ? null : $"{uid}@test.com";
        return new FirebaseClaims(userId, uid, email, isAnon, EmailVerified: isFakeAdminToken && !isAnon);
    }
}
