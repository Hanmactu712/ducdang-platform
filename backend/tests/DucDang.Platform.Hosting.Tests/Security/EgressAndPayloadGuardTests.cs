using System.Net;
using DucDang.Platform.Hosting.Http;
using DucDang.Platform.Primitives.Common.Security;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;
using NSubstitute;

namespace DucDang.Platform.Hosting.Tests.Security;

/// <summary>
/// Verifies SSRF/egress IP-pinning blocks loopback, private, link-local, metadata, and IPv4-mapped IPv6 addresses.
/// </summary>
/// <remarks>
/// Part of the unified <c>DucDang.Platform</c> library.
/// </remarks>
public sealed class EgressAndPayloadGuardTests
{
    [Theory]
    [InlineData("127.0.0.1")]
    [InlineData("10.0.0.1")]
    [InlineData("172.16.0.5")]
    [InlineData("192.168.1.1")]
    [InlineData("169.254.169.254")]
    [InlineData("100.64.0.1")]
    [InlineData("::1")]
    [InlineData("::ffff:127.0.0.1")]
    [InlineData("fc00::1")]
    public void IsBlockedIpAddress_BlocksNonPublicRanges(string ipText)
    {
        OutboundEgressValidator.IsBlockedIpAddress(IPAddress.Parse(ipText)).Should().BeTrue();
    }

    [Fact]
    public async Task ValidateUriAsync_BlocksDnsRebindingToPrivateIp()
    {
        var env = Substitute.For<IHostEnvironment>();
        env.EnvironmentName.Returns(Environments.Production);
        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["AgentOrchestration:AttachmentHostAllowList:0"] = "cdn.example.com"
            })
            .Build();

        var validator = new OutboundEgressValidator(
            env,
            config,
            dnsResolver: (_, _) => Task.FromResult<IPAddress[]>([IPAddress.Parse("169.254.169.254")]));

        var act = () => validator.ValidateUriAsync(new Uri("https://cdn.example.com/file.png"), OutboundEgressProfile.UserAttachment);
        await act.Should().ThrowAsync<EgressValidationException>();
    }
}
