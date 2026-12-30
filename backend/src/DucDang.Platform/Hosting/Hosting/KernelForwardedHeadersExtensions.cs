using System.Net;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace DucDang.Platform.Hosting.Hosting;

/// <summary>
/// Options configuring trusted reverse proxies for <c>ForwardedHeadersMiddleware</c>.
/// Bound from <c>"ForwardedHeaders"</c>.
/// </summary>
/// <remarks>
/// Part of the unified <c>DucDang.Platform</c> library.
/// </remarks>
public sealed class KernelForwardedHeadersOptions
{
    /// <summary>Section Name constant.</summary>
    public const string SectionName = "ForwardedHeaders";

    /// <summary>Explicit IP addresses of trusted reverse proxies.</summary>
    public string[] KnownProxies { get; set; } = [];

    /// <summary>Explicit CIDR networks of trusted reverse proxies (e.g., <c>"10.0.0.0/8"</c>).</summary>
    public string[] KnownNetworks { get; set; } = [];

    /// <summary>Maximum number of proxy hops to process (default <c>1</c>).</summary>
    public int ForwardLimit { get; set; } = 1;
}

/// <summary>
/// Registers <see cref="ForwardedHeadersOptions"/> restricted exclusively to configured proxies/networks.
/// </summary>
/// <remarks>
/// Part of the unified <c>DucDang.Platform</c> library.
/// </remarks>
public static class KernelForwardedHeadersExtensions
{
    /// <summary>Add Kernel Forwarded Headers.</summary>
    /// <param name="services">services.</param>
    /// <param name="configuration">configuration.</param>
    /// <returns>Operation result.</returns>
    public static IServiceCollection AddKernelForwardedHeaders(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configuration);

        var opts = new KernelForwardedHeadersOptions();
        configuration.GetSection(KernelForwardedHeadersOptions.SectionName).Bind(opts);

        services.Configure<ForwardedHeadersOptions>(forwarded =>
        {
            forwarded.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
            forwarded.ForwardLimit = Math.Clamp(opts.ForwardLimit, 1, 10);
            forwarded.KnownNetworks.Clear();
            forwarded.KnownProxies.Clear();

            foreach (var proxy in opts.KnownProxies)
            {
                if (!string.IsNullOrWhiteSpace(proxy) && IPAddress.TryParse(proxy.Trim(), out var ip))
                {
                    forwarded.KnownProxies.Add(ip);
                }
            }

            foreach (var network in opts.KnownNetworks)
            {
                if (!string.IsNullOrWhiteSpace(network) && System.Net.IPNetwork.TryParse(network.Trim(), out var cidr))
                {
                    forwarded.KnownNetworks.Add(new Microsoft.AspNetCore.HttpOverrides.IPNetwork(cidr.BaseAddress, cidr.PrefixLength));
                }
            }
        });

        return services;
    }
}
