using System.Security.Claims;
using DucDang.Platform.Primitives.Application.Configuration;
using DucDang.Platform.Primitives.Application.Security;
using DucDang.Platform.Hosting.Observability;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Authorization.Policy;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace DucDang.Platform.Hosting.Security;

/// <summary>
/// Registers the authoritative Kernel authorization policies and security-audit denial logging.
/// </summary>
/// <remarks>
/// Part of the unified <c>DucDang.Platform</c> library.
/// </remarks>
public static class KernelAuthorizationExtensions
{
    /// <summary>
    /// Registers <see cref="KernelAuthorizationOptions"/>, all <see cref="KernelAuthPolicies"/>,
    /// and <see cref="IAuthorizationMiddlewareResultHandler"/> security-event logging.
    /// </summary>
    public static IServiceCollection AddKernelAuthorization(
        this IServiceCollection services,
        IConfiguration configuration,
        Action<KernelAuthorizationOptions>? configure = null)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configuration);

        services.AddOptions<KernelAuthorizationOptions>()
            .Bind(configuration.GetSection(KernelAuthorizationOptions.SectionName))
            .PostConfigure(opts =>
            {
                opts.AdminUserIds = opts.AdminUserIds
                    .Where(s => !string.IsNullOrWhiteSpace(s))
                    .Select(s => s.Trim())
                    .Distinct(StringComparer.OrdinalIgnoreCase)
                    .ToArray();

                configure?.Invoke(opts);
            })
            .ValidateOnStart();

        services.TryAddSingleton<IValidateOptions<KernelAuthorizationOptions>, KernelAuthorizationOptionsValidator>();
        services.AddSingleton<IAuthorizationMiddlewareResultHandler, KernelAuthorizationMiddlewareResultHandler>();

        services.AddAuthorization(options =>
        {
            options.AddPolicy(KernelAuthPolicies.AuthenticatedUser, policy =>
                policy.RequireAssertion(ctx =>
                {
                    var id = new CurrentIdentity(ctx.User);
                    return id.IsAuthenticated;
                }));

            options.AddPolicy(KernelAuthPolicies.NonAnonymousUser, policy =>
                policy.RequireAssertion(ctx =>
                {
                    var id = new CurrentIdentity(ctx.User);
                    return id.IsAuthenticated && !id.IsAnonymous;
                }));

            options.AddPolicy(KernelAuthPolicies.Administrator, policy =>
                policy.AddRequirements(new AdministratorRequirement()));
        });

        services.AddSingleton<IAuthorizationHandler, AdministratorAuthorizationHandler>();

        return services;
    }

    private sealed class AdministratorRequirement : IAuthorizationRequirement { }

    private sealed class AdministratorAuthorizationHandler(IOptionsMonitor<KernelAuthorizationOptions> authOptions)
        : AuthorizationHandler<AdministratorRequirement>
    {
        protected override Task HandleRequirementAsync(
            AuthorizationHandlerContext context,
            AdministratorRequirement requirement)
        {
            var identity = new CurrentIdentity(context.User);
            if (!identity.IsAuthenticated
                || identity.IsAnonymous
                || !identity.EmailVerified)
            {
                return Task.CompletedTask;
            }

            var adminIds = authOptions.CurrentValue.AdminUserIds;
            var userIdStr = identity.UserId?.ToString();
            var firebaseUid = identity.FirebaseUid;

            if (adminIds.Any(id =>
                (!string.IsNullOrEmpty(userIdStr) && string.Equals(id, userIdStr, StringComparison.OrdinalIgnoreCase))
                || (!string.IsNullOrEmpty(firebaseUid) && string.Equals(id, firebaseUid, StringComparison.OrdinalIgnoreCase))))
            {
                context.Succeed(requirement);
            }

            return Task.CompletedTask;
        }
    }

    private sealed class KernelAuthorizationMiddlewareResultHandler(
        ILogger<KernelAuthorizationMiddlewareResultHandler> logger) : IAuthorizationMiddlewareResultHandler
    {
        private readonly AuthorizationMiddlewareResultHandler _defaultHandler = new();

        public async Task HandleAsync(
            RequestDelegate next,
            HttpContext context,
            AuthorizationPolicy policy,
            PolicyAuthorizationResult authorizeResult)
        {
            if (authorizeResult.Challenged)
            {
                logger.LogWarning(
                    "SecurityEvent=AuthorizationChallenged Status=401 CorrelationId={CorrelationId} Path={Path} Method={Method}",
                    CorrelationContext.CurrentId ?? context.TraceIdentifier,
                    context.Request.Path.Value,
                    context.Request.Method);
            }
            else if (authorizeResult.Forbidden)
            {
                var identity = new CurrentIdentity(context.User);
                logger.LogWarning(
                    "SecurityEvent=AuthorizationForbidden Status=403 CorrelationId={CorrelationId} Path={Path} Method={Method} UserId={UserId}",
                    CorrelationContext.CurrentId ?? context.TraceIdentifier,
                    context.Request.Path.Value,
                    context.Request.Method,
                    identity.UserId);
            }

            await _defaultHandler.HandleAsync(next, context, policy, authorizeResult);
        }
    }
}
