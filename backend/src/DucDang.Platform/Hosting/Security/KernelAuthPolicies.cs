namespace DucDang.Platform.Hosting.Security;

/// <summary>
/// Authoritative platform authorization policy names enforced uniformly across all microservices.
/// </summary>
/// <remarks>
/// Part of the unified <c>DucDang.Platform</c> library.
/// </remarks>
public static class KernelAuthPolicies
{
    /// <summary>End-user client (permanent or anonymous); rejects all internal service callers.</summary>
    public const string AuthenticatedUser = "AuthenticatedUser";

    /// <summary>Permanent (non-anonymous) end-user client; rejects anonymous callers.</summary>
    public const string NonAnonymousUser = "NonAnonymousUser";

    /// <summary>Non-anonymous end-user client with an explicit Admin claim or listed in <c>Authorization:AdminUserIds</c>.</summary>
    public const string Administrator = "Administrator";
}
