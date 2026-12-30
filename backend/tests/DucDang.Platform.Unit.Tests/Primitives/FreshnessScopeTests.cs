using DucDang.Platform.Primitives.Application.Sync;

namespace DucDang.Platform.Unit.Tests.Primitives;

/// <summary>
/// Unit tests for open validated <see cref="FreshnessScope"/>, <see cref="IFreshnessScopeCatalog"/>,
/// and configurable <see cref="PlatformWireConventionsOptions"/> header formatting and parsing.
/// </summary>
/// <remarks>
/// Part of the unified <c>DucDang.Platform</c> library.
/// </remarks>
public sealed class FreshnessScopeTests
{
    private sealed class TestScopeCatalog : IFreshnessScopeCatalog
    {
        private static readonly HashSet<FreshnessScope> s_guidOnly =
        [
            FreshnessScope.Parse("order"),
            FreshnessScope.Parse("wallet")
        ];

        private static readonly HashSet<FreshnessScope> s_all =
        [
            FreshnessScope.Parse("order"),
            FreshnessScope.Parse("wallet"),
            FreshnessScope.Parse("config"),
            FreshnessScope.Parse("einvoice")
        ];

        public IReadOnlySet<FreshnessScope> RegisteredScopes => s_all;

        public IReadOnlySet<FreshnessScope> AdminScopes { get; } = new HashSet<FreshnessScope>
        {
            FreshnessScope.Parse("config")
        };

        public bool RequiresGuidResourceKey(FreshnessScope scope) => s_guidOnly.Contains(scope);
    }

    [Theory]
    [InlineData("order", true)]
    [InlineData("einvoice", true)]
    [InlineData("my_scope-1", true)]
    [InlineData("Order", false)]
    [InlineData("1bad", false)]
    [InlineData("", false)]
    [InlineData("   ", false)]
    [InlineData("has space", false)]
    [InlineData("abcdefghijklmnopqrstuvwxyz0123456", false)]
    public void TryCreate_ValidAndInvalidScopes_EnforcesRegex(string candidate, bool expectedValid)
    {
        var ok = FreshnessScope.TryCreate(candidate, out var scope);

        ok.Should().Be(expectedValid);
        if (expectedValid)
        {
            scope.Value.Should().Be(candidate);
        }
    }

    [Fact]
    public void Parser_UsesConfiguredWireHeadersAndRegisteredCatalog()
    {
        var options = new PlatformWireConventionsOptions();
        options.SyncVersionHeader.Should().Be("X-Sync-Version");
        options.MinSyncVersionHeader.Should().Be("X-Min-Sync-Version");
        options.SourceServiceHeader.Should().Be("x-source-service");
        options.PartitionKeyHeader.Should().Be("x-partition-key");
        options.CorrelationIdHeader.Should().Be("X-Correlation-Id");
        options.WebSocketRevokeChannel.Should().Be("ws:revoke");

        var catalog = new TestScopeCatalog();
        var parser = new SyncFreshnessHeaderParser(catalog, options);
        var orderId = Guid.NewGuid();

        var formatted = parser.Format(FreshnessScope.Parse("order"), orderId, 7);
        formatted.Should().Be($"order:{orderId:D}:7");

        var custom = parser.Format(FreshnessScope.Parse("einvoice"), "ord:abc", 3);
        parser.TryParse($"{formatted},{custom}", out var reqs).Should().BeTrue();
        reqs.Should().HaveCount(2);
        reqs[0].Scope.Value.Should().Be("order");
        reqs[0].ResourceId.Should().Be(orderId);
        reqs[0].MinVersion.Should().Be(7);
        reqs[1].Scope.Value.Should().Be("einvoice");
        reqs[1].ResourceKey.Should().Be("ord:abc");
        reqs[1].MinVersion.Should().Be(3);

        // Unregistered scope rejected
        parser.TryParse($"unknown:{orderId:D}:1", out _).Should().BeFalse();

        // GUID-only scope rejects non-GUID key
        parser.TryParse("order:not-a-guid:1", out _).Should().BeFalse();
    }
}
