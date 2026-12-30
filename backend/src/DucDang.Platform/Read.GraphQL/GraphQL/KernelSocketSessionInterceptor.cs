using System.Security.Claims;
using System.Text.Json;
using DucDang.Platform.Primitives.Application.Security;
using DucDang.Platform.Primitives.Common;
using DucDang.Platform.Hosting.Security;
using HotChocolate.AspNetCore;
using HotChocolate.AspNetCore.Subscriptions;
using HotChocolate.AspNetCore.Subscriptions.Protocols;
using HotChocolate.Execution;
using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace DucDang.Platform.Read.GraphQL;

/// <summary>
/// Shared HotChocolate WebSocket <see cref="DefaultSocketSessionInterceptor"/> validating
/// <c>connection_init</c> <c>Authorization: Bearer &lt;jwt&gt;</c> tokens through the host's
/// <see cref="IFirebaseTokenValidator"/>, enforcing <see cref="KernelGraphQlPolicyDescriptor"/>,
/// resolving <see cref="ICanonicalUserIdResolver"/>, and registering active sessions in
/// <see cref="IKernelWebSocketRegistry"/> for cross-replica revocation (<c>FR-058-11</c>).
/// </summary>
/// <remarks>
/// Part of the unified <c>DucDang.Platform</c> library.
/// </remarks>
public sealed class KernelSocketSessionInterceptor : DefaultSocketSessionInterceptor
{
    /// <summary>Socket User Id Key constant.</summary>
    public const string SocketUserIdKey = "KernelSocketUserId";
    /// <summary>Socket Claims Key constant.</summary>
    public const string SocketClaimsKey = "KernelSocketClaims";
    /// <summary>Socket Connection Id Key constant.</summary>
    public const string SocketConnectionIdKey = "KernelSocketConnectionId";
    private const string BearerPrefix = "Bearer ";

    private readonly IFirebaseTokenValidator tokenValidator;
    private readonly KernelGraphQlPolicyDescriptor policyDescriptor;
    private readonly ILogger<KernelSocketSessionInterceptor>? logger;
    private readonly IAuthorizationService? authorizationService;
    private readonly IKernelWebSocketRegistry? webSocketRegistry;
    private readonly ICanonicalUserIdResolver? canonicalUserIdResolver;
    private readonly IUserLifecycleGuard? userLifecycleGuard;
    private readonly IServiceScopeFactory? scopeFactory;

    /// <summary>
    /// Root/singleton-safe DI activation constructor for HotChocolate's
    /// <c>ISocketSessionInterceptor</c> registration; scoped collaborators
    /// (<see cref="IAuthorizationService"/>, <see cref="ICanonicalUserIdResolver"/>,
    /// <see cref="IUserLifecycleGuard"/>) are resolved per connection via
    /// <c>HttpContext.RequestServices</c> or <see cref="IServiceScopeFactory"/>.
    /// </summary>
    [ActivatorUtilitiesConstructor]
    public KernelSocketSessionInterceptor(
        IFirebaseTokenValidator tokenValidator,
        KernelGraphQlPolicyDescriptor policyDescriptor,
        ILogger<KernelSocketSessionInterceptor>? logger = null,
        IKernelWebSocketRegistry? webSocketRegistry = null,
        IServiceScopeFactory? scopeFactory = null)
        : this(
            tokenValidator,
            policyDescriptor,
            authorizationService: null,
            canonicalUserIdResolver: null,
            userLifecycleGuard: null,
            webSocketRegistry: webSocketRegistry,
            logger: logger,
            scopeFactory: scopeFactory)
    {
    }

    /// <summary>
    /// Explicit constructor allowing unit tests to inject scoped collaborators directly.
    /// </summary>
    public KernelSocketSessionInterceptor(
        IFirebaseTokenValidator tokenValidator,
        KernelGraphQlPolicyDescriptor policyDescriptor,
        IAuthorizationService? authorizationService,
        ICanonicalUserIdResolver? canonicalUserIdResolver = null,
        IUserLifecycleGuard? userLifecycleGuard = null,
        IKernelWebSocketRegistry? webSocketRegistry = null,
        ILogger<KernelSocketSessionInterceptor>? logger = null,
        IServiceScopeFactory? scopeFactory = null)
    {
        this.tokenValidator = tokenValidator;
        this.policyDescriptor = policyDescriptor;
        this.authorizationService = authorizationService;
        this.canonicalUserIdResolver = canonicalUserIdResolver;
        this.userLifecycleGuard = userLifecycleGuard;
        this.webSocketRegistry = webSocketRegistry;
        this.logger = logger;
        this.scopeFactory = scopeFactory;
    }

    /// <summary>On Connect Async.</summary>
    /// <param name="session">session.</param>
    /// <param name="connectionInitMessage">connection Init Message.</param>
    /// <param name="cancellationToken">cancellation Token.</param>
    /// <returns>Operation result.</returns>
    public override async ValueTask<ConnectionStatus> OnConnectAsync(
        ISocketSession session,
        IOperationMessagePayload connectionInitMessage,
        CancellationToken cancellationToken = default)
    {
        var httpContext = session.Connection.HttpContext;
        var requestServices = httpContext?.RequestServices;
        var registry = webSocketRegistry ?? requestServices?.GetService<IKernelWebSocketRegistry>();

        AsyncServiceScope? ownedScope = null;
        if (requestServices is null && scopeFactory is not null)
        {
            ownedScope = scopeFactory.CreateAsyncScope();
        }

        try
        {
            var scopedProvider = requestServices ?? ownedScope?.ServiceProvider;
            var authService = authorizationService ?? scopedProvider?.GetService<IAuthorizationService>();
            var resolver = canonicalUserIdResolver ?? scopedProvider?.GetService<ICanonicalUserIdResolver>();
            var guard = userLifecycleGuard ?? scopedProvider?.GetService<IUserLifecycleGuard>();
            registry ??= scopedProvider?.GetService<IKernelWebSocketRegistry>();

            var authHeader = ExtractAuthorizationHeader(connectionInitMessage);
            if (!string.IsNullOrWhiteSpace(authHeader))
            {
                if (!authHeader.StartsWith(BearerPrefix, StringComparison.OrdinalIgnoreCase))
                {
                    logger?.LogWarning("SecurityEvent=GraphQlWsRejected Reason=UnsupportedScheme");
                    return ConnectionStatus.Reject("Authorization header must use Bearer scheme.");
                }

                var rawToken = authHeader[BearerPrefix.Length..].Trim();
                if (string.IsNullOrWhiteSpace(rawToken))
                {
                    return ConnectionStatus.Reject("Authentication token is missing.");
                }

                FirebaseClaims? claims;
                try
                {
                    claims = await tokenValidator.ValidateAsync(rawToken, cancellationToken).ConfigureAwait(false);
                }
                catch (Exception ex)
                {
                    logger?.LogWarning(ex, "SecurityEvent=GraphQlWsRejected Reason=TokenValidationException");
                    return ConnectionStatus.Reject("Invalid or expired authentication token.");
                }

                if (claims is null || claims.UserId == Guid.Empty)
                {
                    logger?.LogWarning("SecurityEvent=GraphQlWsRejected Reason=InvalidToken");
                    return ConnectionStatus.Reject("Invalid or expired authentication token.");
                }

                var principal = BuildPrincipal(claims);
                if (!await AuthorizePrincipalAsync(principal, claims.IsAnonymous, authService).ConfigureAwait(false))
                {
                    logger?.LogWarning("SecurityEvent=GraphQlWsRejected Reason=PolicyRejected Policy={Policy} UserId={UserId}",
                        policyDescriptor.AuthorizationPolicy, claims.UserId);
                    return ConnectionStatus.Reject("Authorization policy denied GraphQL WebSocket connection.");
                }

                var resolvedUserId = resolver is not null
                    ? await resolver.ResolveAsync(claims.UserId, claims.FirebaseUid, cancellationToken).ConfigureAwait(false)
                    : claims.UserId;

                if (guard is not null)
                {
                    var decision = await guard.EvaluateAsync(
                        resolvedUserId,
                        claims.FirebaseUid,
                        policyDescriptor.LifecycleAction,
                        cancellationToken).ConfigureAwait(false);
                    if (!decision.IsAllowed)
                    {
                        logger?.LogWarning("SecurityEvent=GraphQlWsRejected Reason={ErrorCode} UserId={UserId}",
                            decision.ErrorCode ?? PlatformErrorCodes.Forbidden, resolvedUserId);
                        return ConnectionStatus.Reject(decision.ErrorCode ?? PlatformErrorCodes.Forbidden);
                    }
                }

                session.Connection.ContextData[SocketUserIdKey] = resolvedUserId;
                session.Connection.ContextData[SocketClaimsKey] = claims;

                var connectStatus = await base.OnConnectAsync(session, connectionInitMessage, cancellationToken).ConfigureAwait(false);
                if (connectStatus.Accepted)
                {
                    RegisterSocket(session, resolvedUserId, registry);
                }

                return connectStatus;
            }

            // Fall back to authenticated user upgrade context ONLY if non-internal and satisfies exact policy
            if (httpContext?.User?.Identity?.IsAuthenticated == true)
            {
                var identity = new CurrentIdentity(httpContext.User);
                if (identity.UserId is Guid uid && uid != Guid.Empty
                    && await AuthorizePrincipalAsync(httpContext.User, identity.IsAnonymous, authService).ConfigureAwait(false))
                {
                    var firebaseUid = identity.FirebaseUid
                        ?? httpContext.User.FindFirst("user_id")?.Value
                        ?? httpContext.User.FindFirst(ClaimTypes.NameIdentifier)?.Value
                        ?? httpContext.User.FindFirst("sub")?.Value;

                    var resolvedUserId = resolver is not null
                        ? await resolver.ResolveAsync(uid, firebaseUid, cancellationToken).ConfigureAwait(false)
                        : uid;

                    if (guard is not null)
                    {
                        var decision = await guard.EvaluateAsync(
                            resolvedUserId,
                            firebaseUid,
                            policyDescriptor.LifecycleAction,
                            cancellationToken).ConfigureAwait(false);
                        if (!decision.IsAllowed)
                        {
                            logger?.LogWarning("SecurityEvent=GraphQlWsRejected Reason={ErrorCode} UserId={UserId}",
                                decision.ErrorCode ?? PlatformErrorCodes.Forbidden, resolvedUserId);
                            return ConnectionStatus.Reject(decision.ErrorCode ?? PlatformErrorCodes.Forbidden);
                        }
                    }

                    session.Connection.ContextData[SocketUserIdKey] = resolvedUserId;
                    var connectStatus = await base.OnConnectAsync(session, connectionInitMessage, cancellationToken).ConfigureAwait(false);
                    if (connectStatus.Accepted)
                    {
                        RegisterSocket(session, resolvedUserId, registry);
                    }

                    return connectStatus;
                }
            }

            logger?.LogWarning("SecurityEvent=GraphQlWsRejected Reason=MissingCredentials");
            return ConnectionStatus.Reject("Authentication is required for GraphQL WebSocket connections.");
        }
        finally
        {
            if (ownedScope.HasValue)
            {
                await ownedScope.Value.DisposeAsync().ConfigureAwait(false);
            }
        }
    }

    /// <summary>On Close Async.</summary>
    /// <param name="session">session.</param>
    /// <param name="cancellationToken">cancellation Token.</param>
    /// <returns>Operation result.</returns>
    public override ValueTask OnCloseAsync(
        ISocketSession session,
        CancellationToken cancellationToken = default)
    {
        if (session.Connection.ContextData.TryGetValue(SocketConnectionIdKey, out var connIdObj)
            && connIdObj is string connectionId)
        {
            var registry = webSocketRegistry
                ?? session.Connection.HttpContext?.RequestServices?.GetService<IKernelWebSocketRegistry>();
            registry?.Unregister(connectionId);
        }

        return base.OnCloseAsync(session, cancellationToken);
    }

    private static void RegisterSocket(ISocketSession session, Guid userId, IKernelWebSocketRegistry? registry)
    {
        if (registry is null)
        {
            return;
        }

        var connectionId = Guid.NewGuid().ToString("N");
        session.Connection.ContextData[SocketConnectionIdKey] = connectionId;
        registry.Register(userId, connectionId, session);

        if (session.Connection.HttpContext is { } ctx)
        {
            ctx.RequestAborted.Register(() => registry.Unregister(connectionId));
        }
    }

    private async Task<bool> AuthorizePrincipalAsync(
        ClaimsPrincipal principal,
        bool isAnonymous,
        IAuthorizationService? authService)
    {
        var policy = policyDescriptor.AuthorizationPolicy;
        if (authService is not null)
        {
            var result = await authService.AuthorizeAsync(principal, resource: null, policyName: policy).ConfigureAwait(false);
            return result.Succeeded;
        }

        if (string.Equals(policy, KernelAuthPolicies.AuthenticatedUser, StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        if (string.Equals(policy, KernelAuthPolicies.NonAnonymousUser, StringComparison.OrdinalIgnoreCase))
        {
            return !isAnonymous;
        }

        return false;
    }

    private static ClaimsPrincipal BuildPrincipal(FirebaseClaims claims)
    {
        var identityClaims = new List<Claim>
        {
            new("user_id", claims.UserId.ToString("D")),
            new("sub", claims.FirebaseUid),
            new("email_verified", claims.EmailVerified ? "true" : "false"),
            new("sign_in_provider", claims.IsAnonymous ? "anonymous" : "password"),
            new("is_anonymous", claims.IsAnonymous ? "true" : "false")
        };

        if (!string.IsNullOrWhiteSpace(claims.Email))
        {
            identityClaims.Add(new Claim(ClaimTypes.Email, claims.Email));
        }

        return new ClaimsPrincipal(new ClaimsIdentity(identityClaims, "Bearer"));
    }

    /// <summary>On Request Async.</summary>
    /// <param name="session">session.</param>
    /// <param name="operationSessionId">operation Session Id.</param>
    /// <param name="requestBuilder">request Builder.</param>
    /// <param name="cancellationToken">cancellation Token.</param>
    /// <returns>Operation result.</returns>
    public override ValueTask OnRequestAsync(
        ISocketSession session,
        string operationSessionId,
        OperationRequestBuilder requestBuilder,
        CancellationToken cancellationToken = default)
    {
        if (session.Connection.ContextData.TryGetValue(SocketUserIdKey, out var userObj)
            && userObj is Guid userId
            && userId != Guid.Empty)
        {
            requestBuilder.SetGlobalState("UserId", userId);
        }

        return base.OnRequestAsync(session, operationSessionId, requestBuilder, cancellationToken);
    }

    private static string? ExtractAuthorizationHeader(IOperationMessagePayload payload)
    {
        try
        {
            var dict = payload.As<IReadOnlyDictionary<string, object?>>();
            if (dict is not null)
            {
                foreach (var key in new[] { "Authorization", "authorization" })
                {
                    if (dict.TryGetValue(key, out var val) && val is not null)
                    {
                        var str = val is JsonElement elem && elem.ValueKind == JsonValueKind.String
                            ? elem.GetString()
                            : val.ToString();
                        if (!string.IsNullOrWhiteSpace(str))
                        {
                            return str;
                        }
                    }
                }
            }
        }
        catch
        {
            // Ignore cast mismatch and try JsonElement below
        }

        try
        {
            var doc = payload.As<JsonDocument>();
            if (doc is not null && doc.RootElement.ValueKind == JsonValueKind.Object)
            {
                foreach (var propName in new[] { "Authorization", "authorization" })
                {
                    if (doc.RootElement.TryGetProperty(propName, out var prop) && prop.ValueKind == JsonValueKind.String)
                    {
                        return prop.GetString();
                    }
                }
            }
        }
        catch
        {
            // No readable Authorization property
        }

        return null;
    }
}
