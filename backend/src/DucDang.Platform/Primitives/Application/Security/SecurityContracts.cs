using System.Security.Claims;

namespace DucDang.Platform.Primitives.Application.Security;

/// <summary>
/// Normalized identity claims extracted from a verified authentication principal.
/// </summary>
/// <param name="UserId">Canonical domain user GUID.</param>
/// <param name="FirebaseUid">Provider user identifier string.</param>
/// <param name="Email">Optional email address (never persist raw in domain tables).</param>
/// <param name="IsAnonymous">True for anonymous guest sessions.</param>
/// <param name="EmailVerified">True when the identity provider verified the email address.</param>
/// <remarks>
/// Part of the unified <c>DucDang.Platform</c> library.
/// </remarks>
public sealed record FirebaseClaims(
    Guid UserId,
    string FirebaseUid,
    string? Email,
    bool IsAnonymous,
    bool EmailVerified = false)
{
    /// <summary>Initializes claims deriving <see cref="UserId"/> deterministically from <paramref name="uid"/>.</summary>
    /// <param name="uid">External Firebase UID.</param>
    /// <param name="email">Optional email address (never persist raw in domain tables).</param>
    /// <param name="isAnonymous">True for anonymous guest sessions.</param>
    /// <param name="emailVerified">True when the provider verified the email address.</param>
    public FirebaseClaims(string uid, string? email, bool isAnonymous, bool emailVerified = false)
        : this(Common.Security.FirebaseIdentityResolver.ResolveUserId(uid), uid, email, isAnonymous, emailVerified)
    {
    }

    /// <summary>Alias for <see cref="FirebaseUid"/>.</summary>
    public string Uid => FirebaseUid;
}

/// <summary>
/// Validates raw Firebase ID tokens locally against cached JWKS signing keys.
/// </summary>
/// <remarks>
/// Enforces asymmetric signatures, issuer, audience, expiry, and not-before claims (Constitution VI.2).
/// </remarks>
public interface IFirebaseTokenValidator
{
    /// <summary>Validates <paramref name="idToken"/> without outbound per-request network roundtrips.</summary>
    /// <param name="idToken">Raw JWT bearer token string.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>Verified claims when valid; otherwise <see langword="null"/>.</returns>
    Task<FirebaseClaims?> ValidateAsync(string idToken, CancellationToken ct = default);
}

/// <summary>
/// Authoritative ambient identity abstraction for handlers, queries, and endpoints.
/// </summary>
/// <remarks>
/// Lifetime: Scoped per request. Never forward raw user IDs or JWTs to peer services (Constitution VI.2).
/// </remarks>
public interface ICurrentIdentity
{
    /// <summary>True when the current caller is authenticated.</summary>
    bool IsAuthenticated { get; }

    /// <summary>Canonical domain user GUID, or <see langword="null"/> when unauthenticated.</summary>
    Guid? UserId { get; }

    /// <summary>External Firebase UID when present.</summary>
    string? FirebaseUid { get; }

    /// <summary>Transient caller email claim when present (never persist raw).</summary>
    string? Email { get; }

    /// <summary>True when the email claim is provider-verified.</summary>
    bool EmailVerified { get; }

    /// <summary>True for anonymous guest sessions.</summary>
    bool IsAnonymous { get; }

    /// <summary>Underlying security principal.</summary>
    ClaimsPrincipal Principal { get; }

    /// <summary>Returns the first matching claim value for <paramref name="claimType"/>.</summary>
    /// <param name="claimType">Claim type name.</param>
    /// <returns>Claim value or <see langword="null"/>.</returns>
    string? FindClaimValue(string claimType);
}

/// <summary>
/// Resolves a caller's canonical domain <see cref="Guid"/> user identifier from JWT claims and optional Firebase UID.
/// </summary>
/// <remarks>
/// Part of the unified <c>DucDang.Platform</c> library.
/// </remarks>
public interface ICanonicalUserIdResolver
{
    /// <summary>Resolves the canonical <see cref="Guid"/> identifier for the caller.</summary>
    /// <param name="jwtUserId">User GUID parsed or derived from the JWT.</param>
    /// <param name="firebaseUid">Optional Firebase UID for bound-account alias lookups.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>Canonical user identifier.</returns>
    Task<Guid> ResolveAsync(Guid jwtUserId, string? firebaseUid, CancellationToken ct = default);
}

/// <summary>
/// Default pass-through <see cref="ICanonicalUserIdResolver"/> returning the JWT-derived identifier unchanged.
/// </summary>
/// <remarks>
/// Part of the unified <c>DucDang.Platform</c> library.
/// </remarks>
public sealed class DefaultCanonicalUserIdResolver : ICanonicalUserIdResolver
{
    /// <inheritdoc />
    public Task<Guid> ResolveAsync(Guid jwtUserId, string? firebaseUid, CancellationToken ct = default) =>
        Task.FromResult(jwtUserId);
}

/// <summary>
/// Secret-managed versioned HMAC key-ring options for exact-match email lookup hashes.
/// </summary>
/// <remarks>
/// Excluded from live runtime configuration overrides (Constitution VI.5, VI.6).
/// </remarks>
public sealed class EmailLookupKeyRingOptions
{
    /// <summary>Active key version identifier (e.g. <c>v1</c>).</summary>
    public string ActiveKeyVersion { get; set; } = "v1";

    /// <summary>Versioned HMAC secrets keyed by version identifier.</summary>
    public Dictionary<string, string> Keys { get; set; } = new(StringComparer.Ordinal);
}

/// <summary>
/// Computes versioned keyed HMAC-SHA256 email lookup hashes for Zero-PII exact-match search.
/// </summary>
/// <remarks>
/// Part of the unified <c>DucDang.Platform</c> library.
/// </remarks>
public interface IEmailLookupHashGenerator
{
    /// <summary>Active key version identifier used when computing new hashes.</summary>
    string CurrentKeyVersion { get; }

    /// <summary>Computes the versioned HMAC hash using the active key version.</summary>
    /// <param name="rawEmail">Raw email input (normalized via trim + lowercase).</param>
    /// <returns>Versioned hash or <see langword="null"/> when input is blank.</returns>
    string? ComputeCurrentHash(string? rawEmail);

    /// <summary>Computes candidate hashes across all active and retained key versions for zero-downtime rotation.</summary>
    /// <param name="rawEmail">Raw email input.</param>
    /// <returns>Read-only list of candidate versioned hashes.</returns>
    IReadOnlyList<string> ComputeAllCandidateHashes(string? rawEmail);

    /// <summary>Determines whether <paramref name="existingHash"/> was produced by a non-active key version.</summary>
    /// <param name="existingHash">Persisted hash string.</param>
    /// <returns><see langword="true"/> if rehashing is recommended.</returns>
    bool NeedsRehash(string? existingHash);
}

/// <summary>
/// Classifies an endpoint's required account lifecycle posture for local projection enforcement.
/// </summary>
/// <remarks>
/// Part of the unified <c>DucDang.Platform</c> library.
/// </remarks>
public enum UserLifecycleAction
{
    /// <summary>Standard mutating endpoint blocked during pending deletion and post-erasure.</summary>
    Standard = 0,

    /// <summary>Read-only endpoint permitted during pending deletion grace window.</summary>
    ReadOnly = 1,

    /// <summary>Endpoint explicitly permitted during pending deletion (e.g. cancellation).</summary>
    AllowDuringPendingDeletion = 2,

    /// <summary>Token refresh flow.</summary>
    AuthTokenRefresh = 3,

    /// <summary>System or signed webhook route bypassing user lifecycle checks.</summary>
    WebhookOrSystem = 4
}

/// <summary>
/// Declares the <see cref="UserLifecycleAction"/> posture for an endpoint class or method.
/// </summary>
/// <remarks>
/// Part of the unified <c>DucDang.Platform</c> library.
/// </remarks>
[AttributeUsage(AttributeTargets.Class | AttributeTargets.Method, AllowMultiple = false, Inherited = true)]
public sealed class RequireUserLifecycleActionAttribute : Attribute
{
    /// <summary>Configured lifecycle posture.</summary>
    public UserLifecycleAction Action { get; }

    /// <summary>Initializes the attribute with the target lifecycle action.</summary>
    /// <param name="action">Lifecycle posture enforced by <see cref="IUserLifecycleGuard"/>.</param>
    public RequireUserLifecycleActionAttribute(UserLifecycleAction action)
    {
        Action = action;
    }
}

/// <summary>
/// Outcome returned by <see cref="IUserLifecycleGuard"/>.
/// </summary>
/// <param name="IsAllowed">True when the request may proceed.</param>
/// <param name="HttpStatusCode">HTTP status emitted on denial.</param>
/// <param name="ErrorCode">Machine-readable RFC 7807 error code on denial.</param>
/// <param name="Reason">Safe diagnostic explanation without PII.</param>
/// <remarks>
/// Part of the unified <c>DucDang.Platform</c> library.
/// </remarks>
public sealed record UserLifecycleDecision(
    bool IsAllowed,
    int HttpStatusCode = 200,
    string? ErrorCode = null,
    string? Reason = null)
{
    /// <summary>Creates an allow decision.</summary>
    /// <returns>Allow <see cref="UserLifecycleDecision"/>.</returns>
    public static UserLifecycleDecision Allow() => new(true);

    /// <summary>Creates a deny decision with status code, error code, and reason.</summary>
    /// <param name="httpStatusCode">HTTP status code.</param>
    /// <param name="errorCode">Stable RFC 7807 error code.</param>
    /// <param name="reason">Safe diagnostic reason.</param>
    /// <returns>Deny <see cref="UserLifecycleDecision"/>.</returns>
    public static UserLifecycleDecision Deny(int httpStatusCode, string errorCode, string reason) =>
        new(false, httpStatusCode, errorCode, reason);
}

/// <summary>
/// Service-local fail-closed account lifecycle guard backed by local event-hydrated projections.
/// </summary>
/// <remarks>
/// Part of the unified <c>DucDang.Platform</c> library.
/// </remarks>
public interface IUserLifecycleGuard
{
    /// <summary>Evaluates whether the caller may execute <paramref name="action"/>.</summary>
    /// <param name="userId">Canonical caller user ID.</param>
    /// <param name="firebaseUid">Optional Firebase UID.</param>
    /// <param name="action">Endpoint lifecycle classification.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>Allow or deny decision.</returns>
    ValueTask<UserLifecycleDecision> EvaluateAsync(
        Guid userId,
        string? firebaseUid,
        UserLifecycleAction action,
        CancellationToken ct = default);
}
