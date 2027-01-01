using DucDang.Platform.Hosting.Hosting;
using DucDang.Platform.Hosting.Workers;
using DucDang.Platform.Primitives.Application.Configuration;
using Microsoft.Extensions.Options;

namespace Sample.WriteHost.Workers;

/// <summary>
/// Work item processed asynchronously by <see cref="SampleReceiptQueuedWorker"/>.
/// </summary>
/// <param name="OrderId">Created order identifier.</param>
/// <param name="InvoiceId">Issued e-invoice identifier.</param>
/// <param name="TaxAuthorityCode">Assigned sandbox tax authority verification code.</param>
public sealed record SampleReceiptJob(Guid OrderId, Guid InvoiceId, string? TaxAuthorityCode);

/// <summary>
/// Demonstrates <see cref="KernelQueuedWorker{TItem}"/> preserving caller correlation and W3C trace context
/// across async background processing with graceful shutdown draining.
/// </summary>
public sealed class SampleReceiptQueuedWorker(
    ILogger<SampleReceiptQueuedWorker> logger,
    IOptionsMonitor<PlatformHostOptions> hostOptions)
    : KernelQueuedWorker<SampleReceiptJob>(logger, hostOptions, capacity: 256)
{
    /// <inheritdoc />
    protected override Task ProcessItemAsync(SampleReceiptJob item, string correlationId, CancellationToken stoppingToken)
    {
        logger.LogInformation(
            "Processed sample receipt dispatch for Order={OrderId}, Invoice={InvoiceId}, CqtCode={TaxAuthorityCode}, CorrelationId={CorrelationId}",
            item.OrderId,
            item.InvoiceId,
            item.TaxAuthorityCode ?? "none",
            correlationId);
        return Task.CompletedTask;
    }
}

/// <summary>
/// Demonstrates <see cref="KernelPeriodicWorker"/> using <see cref="PeriodicTimer"/>, startup jitter,
/// fresh per-tick correlation scopes, and telemetry metrics.
/// </summary>
public sealed class SampleReconciliationPeriodicWorker(
    ILogger<SampleReconciliationPeriodicWorker> logger,
    TimeProvider timeProvider)
    : KernelPeriodicWorker(logger, timeProvider)
{
    /// <inheritdoc />
    protected override TimeSpan Interval => TimeSpan.FromMinutes(5);

    /// <inheritdoc />
    protected override Task ExecuteTickAsync(string correlationId, CancellationToken stoppingToken)
    {
        logger.LogInformation(
            "Sample periodic reconciliation tick completed. CorrelationId={CorrelationId}",
            correlationId);
        return Task.CompletedTask;
    }
}

/// <summary>
/// Registers sample queued and periodic background workers.
/// </summary>
public static class SampleWorkersExtensions
{
    /// <summary>Registers <see cref="SampleReceiptQueuedWorker"/> and <see cref="SampleReconciliationPeriodicWorker"/>.</summary>
    public static IServiceCollection AddSampleWorkers(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);

        services.AddSingleton<SampleReceiptQueuedWorker>();
        services.AddSingleton<IKernelBackgroundQueue<SampleReceiptJob>>(sp => sp.GetRequiredService<SampleReceiptQueuedWorker>());
        services.AddHostedService(sp => sp.GetRequiredService<SampleReceiptQueuedWorker>());
        services.AddHostedService<SampleReconciliationPeriodicWorker>();

        return services;
    }
}
