using HotChocolate.AspNetCore;
using HotChocolate.Execution.Configuration;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using DucDang.Platform.Hosting.Configuration;
using DucDang.Platform.Hosting.Hosting;
using DucDang.Platform.Hosting.Security;
using DucDang.Platform.Primitives.Application.Security;

namespace DucDang.Platform.Read.GraphQL;

/// <summary>
/// Attaches hardened HotChocolate read-only consumer and admin GraphQL hosting onto a <see cref="PlatformHostProfile"/>
/// while keeping <c>DucDang.Platform.Hosting</c> completely free of <c>HotChocolate</c> dependencies.
/// </summary>
/// <remarks>
/// Registers <see cref="IKernelWebSocketRegistry"/>, <c>GraphQL</c> endpoint authorization policies,
/// mutation-ban validation, and non-production IDE gating.
/// </remarks>
public static class PlatformReadGraphQlProfileExtensions
{
    private const string GraphQlEndpointPolicyName = "Kernel.GraphQL";

    /// <summary>Configures consumer and/or admin read-only GraphQL schemas and routes on <paramref name="profile"/>.</summary>
    /// <param name="profile">Declarative host profile.</param>
    /// <param name="configureConsumerSchema">Optional consumer schema configurator.</param>
    /// <param name="configureAdminSchema">Optional admin schema configurator.</param>
    /// <returns>The updated <paramref name="profile"/>.</returns>
    public static PlatformHostProfile UsePlatformReadGraphQl(
        this PlatformHostProfile profile,
        Action<IRequestExecutorBuilder>? configureConsumerSchema = null,
        Action<IRequestExecutorBuilder>? configureAdminSchema = null)
    {
        ArgumentNullException.ThrowIfNull(profile);

        profile.ConfigureGraphQlServices = (services, configuration, environment, p) =>
        {
            services.TryAddSingleton<IKernelWebSocketRegistry, InMemoryKernelWebSocketRegistry>();

            if (p.EnableGraphQl)
            {
                services.AddKernelGraphQl(
                    configuration,
                    environment,
                    p.GraphQlAuthorizationPolicy,
                    configureConsumerSchema,
                    p.GraphQlLifecycleAction);

                var graphqlBasePolicy = p.GraphQlAuthorizationPolicy;
                var hostEnv = environment;
                services.Configure<Microsoft.AspNetCore.Authorization.AuthorizationOptions>(authOpts =>
                {
                    authOpts.AddPolicy(GraphQlEndpointPolicyName, policy => policy.RequireAssertion(async ctx =>
                    {
                        if (ctx.Resource is HttpContext httpContext)
                        {
                            if (httpContext.WebSockets.IsWebSocketRequest)
                            {
                                return true;
                            }

                            if (HttpMethods.IsGet(httpContext.Request.Method)
                                && hostEnv.IsDevelopment()
                                && !httpContext.Request.Query.ContainsKey("query"))
                            {
                                return true;
                            }
                        }

                        if (ctx.User.Identity?.IsAuthenticated != true)
                        {
                            return false;
                        }

                        var identity = new CurrentIdentity(ctx.User);
                        var authService = (ctx.Resource as HttpContext)?.RequestServices
                            .GetService<Microsoft.AspNetCore.Authorization.IAuthorizationService>();
                        if (authService is not null)
                        {
                            var authResult = await authService
                                .AuthorizeAsync(ctx.User, resource: null, policyName: graphqlBasePolicy)
                                .ConfigureAwait(false);
                            return authResult.Succeeded;
                        }

                        if (string.Equals(graphqlBasePolicy, KernelAuthPolicies.AuthenticatedUser, StringComparison.Ordinal))
                        {
                            return identity.UserId is Guid authenticatedUid && authenticatedUid != Guid.Empty;
                        }

                        if (string.Equals(graphqlBasePolicy, KernelAuthPolicies.NonAnonymousUser, StringComparison.Ordinal))
                        {
                            return !identity.IsAnonymous && identity.UserId is Guid nonAnonUid && nonAnonUid != Guid.Empty;
                        }

                        return false;
                    }));
                });
            }

            if (p.EnableAdminGraphQl)
            {
                services.AddKernelAdminGraphQl(configuration, environment, configureAdminSchema);
            }
        };

        profile.MapGraphQlEndpoints = (app, p) =>
        {
            var enableIde = KernelSecretResolver.IsDevelopmentOrTest(app.Environment);
            if (p.EnableGraphQl)
            {
                app.MapGraphQL("/graphql")
                    .RequireAuthorization(GraphQlEndpointPolicyName)
                    .WithMetadata(new RequireUserLifecycleActionAttribute(p.GraphQlLifecycleAction))
                    .WithOptions(new GraphQLServerOptions { Tool = { Enable = enableIde } });
            }

            if (p.EnableAdminGraphQl)
            {
                app.MapGraphQL("/graphql/admin", schemaName: KernelGraphQlExtensions.AdminSchemaName)
                    .RequireAuthorization(KernelAuthPolicies.Administrator)
                    .WithOptions(new GraphQLServerOptions { Tool = { Enable = enableIde } });
            }
        };

        return profile;
    }
}
