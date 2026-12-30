namespace DucDang.Platform.Messaging.Workers;

/// <summary>
/// Service-owned retention cleanup hook invoked by <see cref="EnvelopeRetentionCleanupWorker"/>
/// within a dedicated DI scope so shared messaging infrastructure never references service-specific tables (<c>Constitution I</c>).
/// </summary>
/// <remarks>
/// Part of the unified <c>DucDang.Platform</c> library.
/// </remarks>
public interface IRetentionCleanupHook
{
    /// <summary>Executes service-scoped retention cleanup using <paramref name="utcNow"/>.</summary>
    Task ExecuteCleanupAsync(DateTimeOffset utcNow, CancellationToken ct = default);
}
