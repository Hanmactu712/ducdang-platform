using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.FileProviders;

namespace DucDang.Platform.Hosting.Configuration;

/// <summary>
/// Layered configuration helpers loading an optional local <c>appsettings.Base.json</c> beneath service-specific settings.
/// </summary>
/// <remarks>
/// Probes only <c>ContentRootPath</c> and <c>AppContext.BaseDirectory</c>; never walks parent directories.
/// When absent, consuming applications boot cleanly with safe product-agnostic C# <c>IOptions&lt;T&gt;</c> defaults.
/// </remarks>
public static class PlatformConfigurationExtensions
{
    /// <summary>Canonical optional base configuration filename.</summary>
    public const string BaseConfigFileName = "appsettings.Base.json";

    /// <summary>Inserts an optional local <c>appsettings.Base.json</c> immediately before the first service JSON configuration source when located.</summary>
    /// <param name="builder">Web application builder.</param>
    /// <returns>The builder for chaining.</returns>
    public static WebApplicationBuilder InsertPlatformBaseConfiguration(this WebApplicationBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        string? resolvedDir = null;
        if (File.Exists(Path.Combine(builder.Environment.ContentRootPath, BaseConfigFileName)))
        {
            resolvedDir = builder.Environment.ContentRootPath;
        }
        else if (File.Exists(Path.Combine(AppContext.BaseDirectory, BaseConfigFileName)))
        {
            resolvedDir = AppContext.BaseDirectory;
        }

        if (resolvedDir is null)
        {
            return builder;
        }

        var source = new Microsoft.Extensions.Configuration.Json.JsonConfigurationSource
        {
            FileProvider = new PhysicalFileProvider(resolvedDir),
            Path = BaseConfigFileName,
            Optional = true,
            ReloadOnChange = true
        };
        source.ResolveFileProvider();

        var insertIndex = 0;
        for (var i = 0; i < builder.Configuration.Sources.Count; i++)
        {
            if (builder.Configuration.Sources[i] is Microsoft.Extensions.Configuration.Json.JsonConfigurationSource)
            {
                insertIndex = i;
                break;
            }

            insertIndex = i + 1;
        }

        builder.Configuration.Sources.Insert(insertIndex, source);
        return builder;
    }
}
