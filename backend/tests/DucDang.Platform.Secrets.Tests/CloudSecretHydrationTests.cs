using DucDang.Platform.Hosting.Configuration;

namespace DucDang.Platform.Secrets.Tests;

/// <summary>
/// Verifies synchronous <c>env://</c> resolution, async pre-build <c>secret://</c> cloud hydration,
/// <c>5m</c> background refresh with last-known-good retention during outages, and versioned key-ring updates.
/// </summary>
/// <remarks>
/// Part of the unified <c>DucDang.Platform</c> library.
/// </remarks>
public sealed class CloudSecretHydrationTests
{
    private sealed class StubVaultSource(string name, Func<string, CancellationToken, Task<CloudSecretValue?>> fetch) : IAsyncSecretVaultSource
    {
        public string Name => name;
        public Task<CloudSecretValue?> FetchSecretAsync(string secretKey, CancellationToken ct = default) => fetch(secretKey, ct);
    }

    [Fact]
    public async Task HydrateAndRefresh_RetainsLastKnownGood_DuringTransientVaultOutage()
    {
        var failVault = false;
        var version = 1;
        var vault = new StubVaultSource("stub-vault", (_, _) =>
        {
            if (failVault)
            {
                throw new TimeoutException("Vault unreachable");
            }

            return Task.FromResult<CloudSecretValue?>(new CloudSecretValue($"secret-v{version}", $"v{version}", DateTimeOffset.UtcNow));
        });

        var cache = new CloudSecretCache();
        var count = await cache.HydrateAsync([vault], ["api-key"], required: true);
        count.Should().Be(1);
        cache.TryGetSecret("api-key", out var initial).Should().BeTrue();
        initial.Should().Be("secret-v1");
        cache.IsDegraded.Should().BeFalse();

        // Simulate transient outage during refresh -> retains LKG and marks degraded
        failVault = true;
        await cache.RefreshAsync([vault], ["api-key"]);
        cache.TryGetSecret("api-key", out var lkg).Should().BeTrue();
        lkg.Should().Be("secret-v1");
        cache.IsDegraded.Should().BeTrue();

        // Simulate recovery with rotated key version
        failVault = false;
        version = 2;
        await cache.RefreshAsync([vault], ["api-key"]);
        cache.TryGetSecret("api-key", out var rotated).Should().BeTrue();
        rotated.Should().Be("secret-v2");
        cache.IsDegraded.Should().BeFalse();
    }

    [Fact]
    public async Task HydrateRequired_MissingSecret_FailsFast()
    {
        var vault = new StubVaultSource("empty", (_, _) => Task.FromResult<CloudSecretValue?>(null));
        var cache = new CloudSecretCache();

        var act = () => cache.HydrateAsync([vault], ["missing-key"], required: true);
        await act.Should().ThrowAsync<InvalidOperationException>()
            .WithMessage("*missing-key*");
    }

    [Fact]
    public void EnvironmentSecretSource_ResolvesSynchronously()
    {
        Environment.SetEnvironmentVariable("PLATFORM_TEST_SECRET_059", "env-val-1");
        try
        {
            var src = new EnvironmentSecretSource();
            src.TryGetSecret("PLATFORM_TEST_SECRET_059", out var val).Should().BeTrue();
            val.Should().Be("env-val-1");
        }
        finally
        {
            Environment.SetEnvironmentVariable("PLATFORM_TEST_SECRET_059", null);
        }
    }
}
