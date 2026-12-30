using DucDang.Platform.Primitives.Application.Security;
using Microsoft.Extensions.Options;

namespace DucDang.Platform.Read.GraphQL;

/// <summary>
/// GraphQL execution depth and complexity options bound from the <c>"GraphQl"</c> section.
/// </summary>
/// <remarks>
/// Part of the unified <c>DucDang.Platform</c> library.
/// </remarks>
public sealed class KernelGraphQlOptions
{
    /// <summary>Section Name constant.</summary>
    public const string SectionName = "GraphQl";

    /// <summary>Maximum allowed GraphQL selection depth (<c>1..50</c>, default <c>10</c>).</summary>
    public int MaxExecutionDepth { get; set; } = 10;

    /// <summary>Maximum allowed operation cost/complexity (<c>10..10000</c>, default <c>250</c>).</summary>
    public int MaxOperationComplexity { get; set; } = 250;
}

/// <summary>
/// Records the authorization policy and lifecycle posture enforced for a service's <c>/graphql</c> HTTP and WebSocket surface.
/// </summary>
public sealed record KernelGraphQlPolicyDescriptor(
    string AuthorizationPolicy,
    UserLifecycleAction LifecycleAction = UserLifecycleAction.Standard);

/// <summary>
/// Startup validator for <see cref="KernelGraphQlOptions"/>.
/// </summary>
public sealed class KernelGraphQlOptionsValidator : IValidateOptions<KernelGraphQlOptions>
{
    /// <summary>Validate.</summary>
    /// <param name="name">name.</param>
    /// <param name="options">options.</param>
    /// <returns>Operation result.</returns>
    public ValidateOptionsResult Validate(string? name, KernelGraphQlOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);
        var failures = new List<string>();

        if (options.MaxExecutionDepth is < 1 or > 50)
        {
            failures.Add("GraphQl:MaxExecutionDepth must be between 1 and 50.");
        }

        if (options.MaxOperationComplexity is < 10 or > 10_000)
        {
            failures.Add("GraphQl:MaxOperationComplexity must be between 10 and 10000.");
        }

        return failures.Count > 0
            ? ValidateOptionsResult.Fail(failures)
            : ValidateOptionsResult.Success;
    }
}
