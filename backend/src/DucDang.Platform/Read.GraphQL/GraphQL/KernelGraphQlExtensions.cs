using System.Security.Claims;
using DucDang.Platform.Hosting.Configuration;
using DucDang.Platform.Hosting.Security;
using DucDang.Platform.Primitives.Application.Security;
using DucDang.Platform.Primitives.Common;
using HotChocolate;
using HotChocolate.Execution.Configuration;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;

namespace DucDang.Platform.Read.GraphQL;

/// <summary>
/// Service metadata exposed by every microservice's isolated <c>/graphql/admin</c> schema.
/// </summary>
/// <remarks>
/// Part of the unified <c>DucDang.Platform</c> library.
/// </remarks>
public sealed record AdminServiceInfoDto(string ServiceName, string SchemaVersion);

/// <summary>
/// Registers hardened HotChocolate GraphQL HTTP and WebSocket configuration.
/// </summary>
/// <remarks>
/// Part of the unified <c>DucDang.Platform</c> library.
/// </remarks>
public static class KernelGraphQlExtensions
{
    /// <summary>Admin Schema Name constant.</summary>
    public const string AdminSchemaName = "admin";
    /// <summary>Admin Schema Version constant.</summary>
    public const string AdminSchemaVersion = "1.0.0";

    /// <summary>Add Kernel Graph Ql.</summary>
    /// <param name="services">services.</param>
    /// <param name="configuration">configuration.</param>
    /// <param name="environment">environment.</param>
    /// <param name="authorizationPolicy">authorization Policy.</param>
    /// <param name="configureSchema">configure Schema.</param>
    /// <param name="lifecycleAction">lifecycle Action.</param>
    /// <returns>Operation result.</returns>
    public static IRequestExecutorBuilder AddKernelGraphQl(
        this IServiceCollection services,
        IConfiguration configuration,
        IHostEnvironment environment,
        string authorizationPolicy = KernelAuthPolicies.AuthenticatedUser,
        Action<IRequestExecutorBuilder>? configureSchema = null,
        UserLifecycleAction lifecycleAction = UserLifecycleAction.Standard)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configuration);
        ArgumentNullException.ThrowIfNull(environment);

        services.AddOptions<KernelGraphQlOptions>()
            .Bind(configuration.GetSection(KernelGraphQlOptions.SectionName))
            .ValidateOnStart();
        services.TryAddSingleton<IValidateOptions<KernelGraphQlOptions>, KernelGraphQlOptionsValidator>();

        var opts = new KernelGraphQlOptions();
        configuration.GetSection(KernelGraphQlOptions.SectionName).Bind(opts);

        services.AddSingleton(new KernelGraphQlPolicyDescriptor(authorizationPolicy, lifecycleAction));

        var isDevOrTest = KernelSecretResolver.IsDevelopmentOrTest(environment);

        var graphqlBuilder = services.AddGraphQLServer()
            .AddMaxExecutionDepthRule(opts.MaxExecutionDepth)
            .ModifyCostOptions(cost =>
            {
                cost.MaxFieldCost = opts.MaxOperationComplexity;
                cost.MaxTypeCost = opts.MaxOperationComplexity;
                cost.EnforceCostLimits = true;
            })
            .DisableIntrospection(!isDevOrTest)
            .AddHttpRequestInterceptor(async (httpContext, _, requestBuilder, cancellationToken) =>
            {
                httpContext.Response.Headers.CacheControl = "no-store";
                httpContext.Response.Headers.Pragma = "no-cache";

                var identity = httpContext.RequestServices.GetService<ICurrentIdentity>();
                if (identity?.UserId is Guid userId && userId != Guid.Empty)
                {
                    var firebaseUid = identity.FirebaseUid
                        ?? httpContext.User.FindFirst("user_id")?.Value
                        ?? httpContext.User.FindFirst(ClaimTypes.NameIdentifier)?.Value
                        ?? httpContext.User.FindFirst("sub")?.Value;

                    var resolvedUserId = userId;
                    var resolver = httpContext.RequestServices.GetService<ICanonicalUserIdResolver>();
                    if (resolver is not null)
                    {
                        resolvedUserId = await resolver.ResolveAsync(userId, firebaseUid, cancellationToken)
                            .ConfigureAwait(false);
                    }

                    var guard = httpContext.RequestServices.GetService<IUserLifecycleGuard>();
                    if (guard is not null)
                    {
                        var decision = await guard.EvaluateAsync(resolvedUserId, firebaseUid, lifecycleAction, cancellationToken)
                            .ConfigureAwait(false);
                        if (!decision.IsAllowed)
                        {
                            throw new GraphQLException(
                                ErrorBuilder.New()
                                    .SetMessage(decision.Reason ?? "Account lifecycle state prevents GraphQL execution.")
                                    .SetCode(decision.ErrorCode ?? PlatformErrorCodes.Forbidden)
                                    .Build());
                        }
                    }

                    requestBuilder.SetGlobalState("UserId", resolvedUserId);
                }
            })
            .AddSocketSessionInterceptor<KernelSocketSessionInterceptor>()
            .ModifyRequestOptions(reqOpts =>
            {
                reqOpts.IncludeExceptionDetails = isDevOrTest;
            });

        configureSchema?.Invoke(graphqlBuilder);
        return graphqlBuilder;
    }

    /// <summary>Add Kernel Admin Graph Ql.</summary>
    /// <param name="services">services.</param>
    /// <param name="configuration">configuration.</param>
    /// <param name="environment">environment.</param>
    /// <param name="configureSchema">configure Schema.</param>
    /// <returns>Operation result.</returns>
    public static IRequestExecutorBuilder AddKernelAdminGraphQl(
        this IServiceCollection services,
        IConfiguration configuration,
        IHostEnvironment environment,
        Action<IRequestExecutorBuilder>? configureSchema = null)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configuration);
        ArgumentNullException.ThrowIfNull(environment);

        services.AddOptions<KernelGraphQlOptions>()
            .Bind(configuration.GetSection(KernelGraphQlOptions.SectionName))
            .ValidateOnStart();
        services.TryAddSingleton<IValidateOptions<KernelGraphQlOptions>, KernelGraphQlOptionsValidator>();

        var opts = new KernelGraphQlOptions();
        configuration.GetSection(KernelGraphQlOptions.SectionName).Bind(opts);

        var isDevOrTest = KernelSecretResolver.IsDevelopmentOrTest(environment);

        var graphqlBuilder = services.AddGraphQLServer(AdminSchemaName)
            .AddMaxExecutionDepthRule(opts.MaxExecutionDepth)
            .ModifyCostOptions(cost =>
            {
                cost.MaxFieldCost = opts.MaxOperationComplexity;
                cost.MaxTypeCost = opts.MaxOperationComplexity;
                cost.EnforceCostLimits = true;
            })
            .DisableIntrospection(!isDevOrTest)
            .AddHttpRequestInterceptor((httpContext, _, requestBuilder, _) =>
            {
                httpContext.Response.Headers.CacheControl = "no-store";
                httpContext.Response.Headers.Pragma = "no-cache";

                var identity = httpContext.RequestServices.GetService<ICurrentIdentity>();
                if (identity?.UserId is Guid userId && userId != Guid.Empty)
                {
                    requestBuilder.SetGlobalState("UserId", userId);
                }

                return ValueTask.CompletedTask;
            })
            .ModifyRequestOptions(reqOpts =>
            {
                reqOpts.IncludeExceptionDetails = isDevOrTest;
            });

        configureSchema?.Invoke(graphqlBuilder);
        return graphqlBuilder;
    }
}
