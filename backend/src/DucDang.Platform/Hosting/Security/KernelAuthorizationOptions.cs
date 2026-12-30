using Microsoft.Extensions.Options;

namespace DucDang.Platform.Hosting.Security;

/// <summary>
/// Platform authorization configuration bound from the <c>"Authorization"</c> section.
/// </summary>
/// <remarks>
/// Part of the unified <c>DucDang.Platform</c> library.
/// </remarks>
public sealed class KernelAuthorizationOptions
{
    /// <summary>Section Name constant.</summary>
    public const string SectionName = "Authorization";

    /// <summary>Explicit allow-list of administrator user IDs (Guid strings or Firebase UIDs).</summary>
    public string[] AdminUserIds { get; set; } = [];

    /// <summary>
    /// Documented anonymous route entries formatted as <c>"METHOD /route/pattern"</c> or <c>"/route/pattern"</c>.
    /// Checked at startup by <see cref="KernelEndpointPolicyValidator"/>.
    /// </summary>
    public string[] AnonymousAllowList { get; set; } = [];

    /// <summary>Explicitly registered custom authentication scheme names (e.g. <c>StripeWebhook</c>, <c>ArtifactAccessLink</c>).</summary>
    public string[] CustomAuthSchemes { get; set; } = [];
}

/// <summary>
/// Startup validator for <see cref="KernelAuthorizationOptions"/>.
/// </summary>
public sealed class KernelAuthorizationOptionsValidator : IValidateOptions<KernelAuthorizationOptions>
{
    /// <summary>Validate.</summary>
    /// <param name="name">name.</param>
    /// <param name="options">options.</param>
    /// <returns>Operation result.</returns>
    public ValidateOptionsResult Validate(string? name, KernelAuthorizationOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);
        var failures = new List<string>();

        foreach (var adminId in options.AdminUserIds)
        {
            if (string.IsNullOrWhiteSpace(adminId))
            {
                failures.Add("Authorization:AdminUserIds must not contain empty or whitespace entries.");
            }
        }

        foreach (var entry in options.AnonymousAllowList)
        {
            if (string.IsNullOrWhiteSpace(entry))
            {
                failures.Add("Authorization:AnonymousAllowList must not contain empty or whitespace entries.");
            }
        }

        return failures.Count > 0
            ? ValidateOptionsResult.Fail(failures)
            : ValidateOptionsResult.Success;
    }
}
