using HotChocolate;
using HotChocolate.Execution.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace DucDang.Platform.Read.GraphQL;

/// <summary>
/// Options controlling depth, cost, and introspection hardening on read-only GraphQL hosts.
/// </summary>
/// <remarks>
/// Configuration section: <c>GraphQL</c>.
/// Production hosts disable introspection and GraphQL IDE automatically (Constitution VI.6).
/// </remarks>
public sealed class PlatformGraphQlOptions
{
    /// <summary>Configuration section name (<c>GraphQL</c>).</summary>
    public const string SectionName = "GraphQL";

    /// <summary>Maximum query nesting depth (default 10).</summary>
    public int MaxExecutionDepth { get; set; } = 10;

    /// <summary>Maximum operation cost ceiling (default 250).</summary>
    public int MaxOperationComplexity { get; set; } = 250;

    /// <summary>Whether schema introspection is disabled (must be <see langword="true"/> in production).</summary>
    public bool DisableIntrospection { get; set; } = true;
}

/// <summary>
/// Startup guard verifying read-only GraphQL schemas declare zero <c>Mutation</c> root types (Constitution B3).
/// </summary>
/// <remarks>
/// Part of the unified <c>DucDang.Platform</c> library.
/// </remarks>
public static class GraphQlMutationForbiddenValidator
{
    /// <summary>Throws <see cref="InvalidOperationException"/> when <paramref name="schema"/> exposes a <c>Mutation</c> root type.</summary>
    /// <param name="schema">Built HotChocolate GraphQL schema.</param>
    public static void ValidateNoMutations(ISchema schema)
    {
        ArgumentNullException.ThrowIfNull(schema);
        if (schema.MutationType is not null)
        {
            throw new InvalidOperationException(
                $"Read-only GraphQL schema '{schema.Name}' forbids Mutation root types, but found '{schema.MutationType.Name}'.");
        }
    }
}

/// <summary>
/// DI registration extensions for hardened read-only HotChocolate GraphQL servers.
/// </summary>
/// <remarks>
/// Part of the unified <c>DucDang.Platform</c> library.
/// </remarks>
public static class PlatformReadGraphQlExtensions
{
    /// <summary>Registers a hardened read-only HotChocolate GraphQL schema with depth, cost, and introspection controls.</summary>
    /// <param name="services">Service collection.</param>
    /// <param name="configureSchema">Delegate registering query and optional subscription types.</param>
    /// <param name="options">Optional hardening options.</param>
    /// <param name="schemaName">Optional HotChocolate schema name (e.g. <c>admin</c>).</param>
    /// <returns>The request executor builder for chaining.</returns>
    public static IRequestExecutorBuilder AddPlatformReadGraphQl(
        this IServiceCollection services,
        Action<IRequestExecutorBuilder> configureSchema,
        PlatformGraphQlOptions? options = null,
        string? schemaName = null)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configureSchema);
        var opts = options ?? new PlatformGraphQlOptions();

        var builder = string.IsNullOrWhiteSpace(schemaName)
            ? services.AddGraphQLServer()
            : services.AddGraphQLServer(schemaName);

        builder
            .AddMaxExecutionDepthRule(opts.MaxExecutionDepth)
            .ModifyCostOptions(cost =>
            {
                cost.MaxFieldCost = opts.MaxOperationComplexity;
                cost.MaxTypeCost = opts.MaxOperationComplexity;
                cost.EnforceCostLimits = true;
            })
            .DisableIntrospection(opts.DisableIntrospection);

        configureSchema(builder);
        return builder;
    }
}
