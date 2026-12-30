using System.ComponentModel.DataAnnotations;
using DucDang.Platform.Primitives.Application.Sync;
using Microsoft.Extensions.Options;

namespace DucDang.Platform.Hosting.Sync;

/// <summary>
/// Configuration options for <see cref="BoundedSyncWaiter"/> and new-user onboarding wallet sync waits.
/// </summary>
/// <remarks>
/// Part of the unified <c>DucDang.Platform</c> library.
/// </remarks>
public sealed class BoundedSyncWaiterOptions
{
    /// <summary>Configuration section name.</summary>
    public const string SectionName = "SyncWait";

    /// <summary>Maximum bounded read-after-write wait duration in milliseconds (default 2000ms).</summary>
    [Range(0, 10_000)]
    public int ReadAfterWriteWaitTimeoutMs { get; set; } = 2000;

    /// <summary>Polling interval in milliseconds during bounded waits (default 75ms).</summary>
    [Range(10, 1000)]
    public int ReadAfterWritePollIntervalMs { get; set; } = 75;

    /// <summary>Maximum onboarding grace age in seconds before missing wallets fail fast (0..300, default 60s).</summary>
    [Range(0, 300)]
    public int NewUserWalletGraceSeconds { get; set; } = 60;
}

/// <summary>
/// Bounded read-after-write poll waiter using <see cref="TimeProvider"/> for deterministic testing.
/// </summary>
/// <remarks>
/// Part of the unified <c>DucDang.Platform</c> library.
/// </remarks>
public sealed class BoundedSyncWaiter(
    IOptions<BoundedSyncWaiterOptions> options,
    TimeProvider? timeProvider = null) : IBoundedSyncWaiter
{
    private readonly BoundedSyncWaiterOptions _options = options.Value;
    private readonly TimeProvider _timeProvider = timeProvider ?? TimeProvider.System;

    /// <inheritdoc />
    public async Task<bool> WaitForSyncAsync(
        Func<CancellationToken, Task<bool>> readinessCheck,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(readinessCheck);

        var timeout = TimeSpan.FromMilliseconds(Math.Max(0, _options.ReadAfterWriteWaitTimeoutMs));
        var pollInterval = TimeSpan.FromMilliseconds(Math.Max(10, _options.ReadAfterWritePollIntervalMs));
        var deadline = _timeProvider.GetUtcNow() + timeout;

        while (true)
        {
            if (await readinessCheck(cancellationToken).ConfigureAwait(false))
            {
                return true;
            }

            var remaining = deadline - _timeProvider.GetUtcNow();
            if (remaining <= TimeSpan.Zero)
            {
                return false;
            }

            var delay = remaining < pollInterval ? remaining : pollInterval;
            await Task.Delay(delay, _timeProvider, cancellationToken).ConfigureAwait(false);
        }
    }
}
