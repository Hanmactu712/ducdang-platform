using System.Security.Claims;
using System.Text.Encodings.Web;
using DucDang.Platform.Hosting.Security;
using DucDang.Platform.Primitives.Application.Security;
using Microsoft.AspNetCore.Authentication;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace DucDang.Platform.Hosting.Security;

/// <summary>
/// Automated-test authentication handler honoring test tokens ONLY when running in
/// <c>IntegrationTest</c> or <c>Testing</c> AND explicitly enabled via <c>AddKernelTestAuthentication()</c>.
/// Grants admin claims ONLY on explicit <c>fake-admin-token-*</c> or <c>test-admin-*</c> prefixes.
/// </summary>
/// <remarks>
/// Part of the unified <c>DucDang.Platform</c> library.
/// </remarks>
public sealed class TestAuthenticationHandler : AuthenticationHandler<AuthenticationSchemeOptions>
{
    /// <summary>Scheme Name constant.</summary>
    public const string SchemeName = "TestAuth";
    /// <summary>Bearer Prefix constant.</summary>
    public const string BearerPrefix = "Bearer ";

    private readonly IFirebaseTokenValidator? _tokenValidator;
    private readonly bool _allowTestTokens;

    /// <summary>Test Authentication Handler.</summary>
    /// <param name="options">options.</param>
    /// <param name="logger">logger.</param>
    /// <param name="encoder">encoder.</param>
    /// <param name="environment">environment.</param>
    /// <param name="tokenValidator">token Validator.</param>
    /// <param name="testAuthMarker">test Auth Marker.</param>
    public TestAuthenticationHandler(
        IOptionsMonitor<AuthenticationSchemeOptions> options,
        ILoggerFactory logger,
        UrlEncoder encoder,
        IHostEnvironment? environment = null,
        IFirebaseTokenValidator? tokenValidator = null,
        KernelTestAuthMarker? testAuthMarker = null)
        : base(options, logger, encoder)
    {
        _tokenValidator = tokenValidator;
        _allowTestTokens = KernelTestAuthMarker.IsEnabled(environment, testAuthMarker);
    }

    /// <summary>Handle Authenticate Async.</summary>
    /// <returns>Operation result.</returns>
    protected override async Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        if (!_allowTestTokens)
        {
            return AuthenticateResult.Fail("Test authentication is enabled only in IntegrationTest or Testing with AddKernelTestAuthentication().");
        }

        var authHeader = Request.Headers.Authorization.ToString();
        if (string.IsNullOrWhiteSpace(authHeader) || !authHeader.StartsWith(BearerPrefix, StringComparison.OrdinalIgnoreCase))
        {
            return AuthenticateResult.NoResult();
        }

        var rawToken = authHeader[BearerPrefix.Length..].Trim();
        if (string.IsNullOrWhiteSpace(rawToken))
        {
            return AuthenticateResult.NoResult();
        }

        FirebaseClaims? claims = null;
        if (_tokenValidator is not null)
        {
            try
            {
                claims = await _tokenValidator.ValidateAsync(rawToken, Context.RequestAborted);
            }
            catch (Exception ex)
            {
                Logger.LogWarning(ex, "Failed to validate test token.");
            }
        }

        if (claims is null)
        {
            return AuthenticateResult.Fail("Invalid test token.");
        }

        var identityClaims = new List<Claim>
        {
            new(ClaimTypes.NameIdentifier, claims.UserId.ToString()),
            new("user_id", claims.UserId.ToString()),
            new("sub", claims.FirebaseUid),
            new("firebase_uid", claims.FirebaseUid),
            new("is_anonymous", claims.IsAnonymous ? "true" : "false"),
            new("email_verified", claims.EmailVerified ? "true" : "false")
        };

        if (!string.IsNullOrWhiteSpace(claims.Email))
        {
            identityClaims.Add(new Claim(ClaimTypes.Email, claims.Email));
        }

        if (KernelTestAuthMarker.IsExplicitAdminTestToken(rawToken))
        {
            identityClaims.Add(new Claim(ClaimTypes.Role, "Admin"));
            identityClaims.Add(new Claim("role", "Admin"));
            identityClaims.Add(new Claim("admin", "true"));
        }

        var identity = new ClaimsIdentity(identityClaims, Scheme.Name);
        var principal = new ClaimsPrincipal(identity);
        var ticket = new AuthenticationTicket(principal, Scheme.Name);

        return AuthenticateResult.Success(ticket);
    }
}
