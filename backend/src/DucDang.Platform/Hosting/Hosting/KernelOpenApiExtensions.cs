using FastEndpoints.Swagger;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using NSwag;
using NSwag.Generation.AspNetCore;

namespace DucDang.Platform.Hosting.Hosting;

/// <summary>
/// Registers FastEndpoints Swagger/OpenAPI documentation strictly outside <c>Production</c>.
/// </summary>
/// <remarks>
/// Part of the unified <c>DucDang.Platform</c> library.
/// </remarks>
public static class KernelOpenApiExtensions
{
    /// <summary>Add Kernel Open Api.</summary>
    /// <param name="services">services.</param>
    /// <param name="title">title.</param>
    /// <param name="environment">environment.</param>
    /// <param name="configureSettings">configure Settings.</param>
    /// <returns>Operation result.</returns>
    public static IServiceCollection AddKernelOpenApi(
        this IServiceCollection services,
        string title,
        IHostEnvironment environment,
        Action<AspNetCoreOpenApiDocumentGeneratorSettings>? configureSettings = null)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentException.ThrowIfNullOrWhiteSpace(title);
        ArgumentNullException.ThrowIfNull(environment);

        if (environment.IsProduction())
        {
            return services;
        }

        services.SwaggerDocument(o =>
        {
            o.MaxEndpointVersion = 1;
            o.DocumentSettings = s =>
            {
                s.Title = title;
                s.Version = "v1";
                s.Description = "DucDang Platform Service API";
                s.AddAuth("Bearer", new OpenApiSecurityScheme
                {
                    Type = OpenApiSecuritySchemeType.Http,
                    Scheme = "bearer",
                    BearerFormat = "JWT",
                    Description = "Enter a valid JWT Bearer token."
                });
                configureSettings?.Invoke(s);
            };
        });

        return services;
    }

    /// <summary>Use Kernel Open Api.</summary>
    /// <param name="app">app.</param>
    /// <returns>Operation result.</returns>
    public static WebApplication UseKernelOpenApi(this WebApplication app)
    {
        ArgumentNullException.ThrowIfNull(app);

        if (!app.Environment.IsProduction())
        {
            app.UseSwaggerGen();
        }

        return app;
    }
}
