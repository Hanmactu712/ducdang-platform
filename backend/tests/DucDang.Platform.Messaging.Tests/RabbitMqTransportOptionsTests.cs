using DucDang.Platform.Messaging.Transports;
using DucDang.Platform.Messaging.Transports.RabbitMq;

namespace DucDang.Platform.Messaging.Tests;

/// <summary>
/// Verifies explicit <see cref="RabbitMqTransportOptions"/> precedence, URL-decoded username prefix matching,
/// missing <c>UserInfo</c>, and password non-matching behavior.
/// </summary>
public sealed class RabbitMqTransportOptionsTests
{
    [Theory]
    [InlineData("amqp://svc-identity:pass@localhost:5672")]
    [InlineData("amqp://localhost:5672")]
    public void ShouldAutoPreDeclareTopology_DefaultEmptyPrefixes_ReturnsTrueForAnyUsername(string uri)
    {
        var opts = new BrokerTransportOptions();
        RabbitMqTransportAdapter.ShouldAutoPreDeclareTopology(uri, opts).Should().BeTrue();
    }

    [Theory]
    [InlineData("amqp://svc-identity:pass@localhost:5672")]
    [InlineData("amqp://SVC-ORDERS:pass@localhost:5672")]
    [InlineData("amqp://svc%2Didentity:pass@localhost:5672")]
    public void ShouldAutoPreDeclareTopology_MatchingScopedUsernamePrefix_ReturnsFalse(string uri)
    {
        var opts = new BrokerTransportOptions
        {
            RabbitMq = new RabbitMqTransportOptions
            {
                ScopedUsernamePrefixes = ["svc-"]
            }
        };

        RabbitMqTransportAdapter.ShouldAutoPreDeclareTopology(uri, opts).Should().BeFalse();
    }

    [Fact]
    public void ShouldAutoPreDeclareTopology_PrefixOnlyInPassword_ReturnsTrue()
    {
        var opts = new BrokerTransportOptions
        {
            RabbitMq = new RabbitMqTransportOptions
            {
                ScopedUsernamePrefixes = ["svc-"]
            }
        };

        RabbitMqTransportAdapter.ShouldAutoPreDeclareTopology("amqp://admin:svc-secret@localhost:5672", opts)
            .Should().BeTrue();
    }

    [Fact]
    public void ShouldAutoPreDeclareTopology_ExplicitTrueOrFalse_OverridesPrefixHeuristic()
    {
        var forceTrue = new BrokerTransportOptions
        {
            RabbitMq = new RabbitMqTransportOptions
            {
                AutoPreDeclareTopology = true,
                ScopedUsernamePrefixes = ["svc-"]
            }
        };
        var forceFalse = new BrokerTransportOptions
        {
            RabbitMq = new RabbitMqTransportOptions
            {
                AutoPreDeclareTopology = false,
                ScopedUsernamePrefixes = []
            }
        };

        RabbitMqTransportAdapter.ShouldAutoPreDeclareTopology("amqp://svc-identity:pass@localhost:5672", forceTrue)
            .Should().BeTrue();
        RabbitMqTransportAdapter.ShouldAutoPreDeclareTopology("amqp://admin:pass@localhost:5672", forceFalse)
            .Should().BeFalse();
    }
}
