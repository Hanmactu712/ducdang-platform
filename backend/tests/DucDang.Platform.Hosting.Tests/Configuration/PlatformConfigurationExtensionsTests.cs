using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using DucDang.Platform.Hosting.Configuration;
using DucDang.Platform.Hosting.Hosting;
using DucDang.Platform.Hosting.Observability;
using DucDang.Platform.Hosting.Security;
using DucDang.Platform.Primitives.Application.Sync;

namespace DucDang.Platform.Hosting.Tests.Configuration;

/// <summary>
/// Verifies <see cref="PlatformConfigurationExtensions.InsertPlatformBaseConfiguration"/> probes only local app roots
/// and never walks parent directories looking for monorepo <c>shared/config/</c> files.
/// </summary>
public sealed class PlatformConfigurationExtensionsTests
{
    [Fact]
    public void InsertPlatformBaseConfiguration_DoesNotWalkParentDirectoriesForSharedConfig()
    {
        var root = Path.Combine(Path.GetTempPath(), $"ddp-cfg-{Guid.NewGuid():N}");
        var sharedDir = Path.Combine(root, "shared", "config");
        var appDir = Path.Combine(root, "app", "ContentRoot");
        Directory.CreateDirectory(sharedDir);
        Directory.CreateDirectory(appDir);

        try
        {
            File.WriteAllText(
                Path.Combine(sharedDir, PlatformConfigurationExtensions.BaseConfigFileName),
                """{ "Sentinel:FromParentShared": "should-not-load" }""");

            var builder = WebApplication.CreateBuilder(new WebApplicationOptions
            {
                EnvironmentName = "Testing",
                ContentRootPath = appDir
            });
            builder.InsertPlatformBaseConfiguration();

            builder.Configuration["Sentinel:FromParentShared"].Should().BeNull();
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    [Fact]
    public void InsertPlatformBaseConfiguration_LoadsOptionalFileFromContentRoot_WhenPresent()
    {
        var appDir = Path.Combine(Path.GetTempPath(), $"ddp-cfg-local-{Guid.NewGuid():N}");
        Directory.CreateDirectory(appDir);

        try
        {
            File.WriteAllText(
                Path.Combine(appDir, PlatformConfigurationExtensions.BaseConfigFileName),
                """{ "LocalBase:Key": "loaded-locally" }""");

            var builder = WebApplication.CreateBuilder(new WebApplicationOptions
            {
                EnvironmentName = "Testing",
                ContentRootPath = appDir
            });
            builder.InsertPlatformBaseConfiguration();

            builder.Configuration["LocalBase:Key"].Should().Be("loaded-locally");
        }
        finally
        {
            Directory.Delete(appDir, recursive: true);
        }
    }

    [Fact]
    public void AddPlatformHost_WithZeroBaseConfigFile_BootsWithSafeOptionsDefaults()
    {
        var appDir = Path.Combine(Path.GetTempPath(), $"ddp-cfg-empty-{Guid.NewGuid():N}");
        Directory.CreateDirectory(appDir);

        try
        {
            var builder = WebApplication.CreateBuilder(new WebApplicationOptions
            {
                EnvironmentName = "Testing",
                ContentRootPath = appDir
            });
            builder.AddPlatformHost("zero-config-service", p =>
            {
                p.IncludeFirebaseJwksHealthCheck = false;
                p.EnableFastEndpoints = false;
            });

            using var app = builder.Build();
            app.Services.GetRequiredService<IOptions<PlatformHostOptions>>().Value.ServiceName.Should().Be("zero-config-service");
            app.Services.GetRequiredService<IOptions<PlatformMetricsOptions>>().Value.ExportMode.Should().Be(MetricsExportMode.Otlp);
            app.Services.GetRequiredService<IOptions<PlatformLoggingOptions>>().Value.Should().NotBeNull();
            app.Services.GetRequiredService<IOptions<PlatformWireConventionsOptions>>().Value.Should().NotBeNull();
            app.Services.GetRequiredService<IOptions<KernelAuthorizationOptions>>().Value.Should().NotBeNull();
        }
        finally
        {
            Directory.Delete(appDir, recursive: true);
        }
    }
}
