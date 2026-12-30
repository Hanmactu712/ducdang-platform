using System.Diagnostics;
using System.Threading.Channels;
using DucDang.Platform.Hosting.Hosting;
using DucDang.Platform.Hosting.Observability;
using DucDang.Platform.Primitives.Application.Configuration;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace DucDang.Platform.Hosting.Workers;

/// <summary>
/// Work item envelope capturing ambient correlation and trace context at enqueue time.
/// </summary>
public readonly record struct CorrelatedWorkItem<TItem>(
    TItem Payload,
    string CorrelationId,
    ActivityContext ParentTraceContext);

/// <summary>
/// Bounded in-memory <see cref="Channel{T}"/> background worker implementing <see cref="IKernelBackgroundQueue{TItem}"/>.
/// Preserves caller correlation and tracing context across async hand-off and drains queued items on shutdown
/// up to <see cref="PlatformHostOptions.ShutdownDrainTimeoutSeconds"/>.
/// </summary>
/// <remarks>
/// Part of the unified <c>DucDang.Platform</c> library.
/// </remarks>
public abstract class KernelQueuedWorker<TItem> : BackgroundService, IKernelBackgroundQueue<TItem>
{
    private readonly Channel<CorrelatedWorkItem<TItem>> _channel;
    private readonly ILogger _logger;
    private readonly PlatformHostOptions? _staticOptions;
    private readonly IOptionsMonitor<PlatformHostOptions>? _optionsMonitor;

    /// <summary>Kernel Queued Worker.</summary>
    /// <param name="logger">logger.</param>
    /// <param name="hostOptions">host Options.</param>
    /// <param name="capacity">capacity.</param>
    protected KernelQueuedWorker(
        ILogger logger,
        IOptions<PlatformHostOptions>? hostOptions = null,
        int capacity = 1024)
    {
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
        _staticOptions = hostOptions?.Value ?? new PlatformHostOptions();

        var boundedOptions = new BoundedChannelOptions(Math.Max(1, capacity))
        {
            FullMode = BoundedChannelFullMode.Wait,
            SingleReader = true,
            SingleWriter = false
        };
        _channel = Channel.CreateBounded<CorrelatedWorkItem<TItem>>(boundedOptions);
    }

    /// <summary>Kernel Queued Worker.</summary>
    /// <param name="logger">logger.</param>
    /// <param name="hostOptions">host Options.</param>
    /// <param name="capacity">capacity.</param>
    protected KernelQueuedWorker(
        ILogger logger,
        IOptionsMonitor<PlatformHostOptions> hostOptions,
        int capacity = 1024)
    {
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
        _optionsMonitor = hostOptions ?? throw new ArgumentNullException(nameof(hostOptions));

        var boundedOptions = new BoundedChannelOptions(Math.Max(1, capacity))
        {
            FullMode = BoundedChannelFullMode.Wait,
            SingleReader = true,
            SingleWriter = false
        };
        _channel = Channel.CreateBounded<CorrelatedWorkItem<TItem>>(boundedOptions);
    }

    /// <summary>Worker Name.</summary>
    /// <returns>Operation result.</returns>
    protected virtual string WorkerName => GetType().Name;

    private PlatformHostOptions CurrentHostOptions =>
        _optionsMonitor?.CurrentValue ?? _staticOptions ?? new PlatformHostOptions();

    /// <inheritdoc />
    public ValueTask EnqueueAsync(TItem item, CancellationToken ct = default)
    {
        var correlationId = CorrelationContext.GetOrCreate();
        var traceContext = Activity.Current?.Context ?? default;
        var envelope = new CorrelatedWorkItem<TItem>(item, correlationId, traceContext);
        return _channel.Writer.WriteAsync(envelope, ct);
    }

    /// <summary>Processes one dequeued item within its captured correlation and trace scope.</summary>
    protected abstract Task ProcessItemAsync(TItem item, string correlationId, CancellationToken stoppingToken);

    /// <summary>Execute Async.</summary>
    /// <param name="stoppingToken">stopping Token.</param>
    /// <returns>Operation result.</returns>
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var drainCts = new CancellationTokenSource();
        var drainTimeout = TimeSpan.FromSeconds(Math.Clamp(CurrentHostOptions.ShutdownDrainTimeoutSeconds, 1, 300));
        using var shutdownRegistration = stoppingToken.Register(() => drainCts.CancelAfter(drainTimeout));

        try
        {
            while (await _channel.Reader.WaitToReadAsync(stoppingToken).ConfigureAwait(false))
            {
                while (!stoppingToken.IsCancellationRequested && _channel.Reader.TryRead(out var workItem))
                {
                    await ExecuteWorkItemAsync(workItem, drainCts.Token).ConfigureAwait(false);
                }
            }
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            // Expected on host shutdown; drain remaining queued items below.
        }

        _channel.Writer.TryComplete();

        try
        {
            while (await _channel.Reader.WaitToReadAsync(drainCts.Token).ConfigureAwait(false))
            {
                while (_channel.Reader.TryRead(out var remaining))
                {
                    if (drainCts.IsCancellationRequested)
                    {
                        break;
                    }

                    await ExecuteWorkItemAsync(remaining, drainCts.Token).ConfigureAwait(false);
                }
            }
        }
        catch (OperationCanceledException) when (drainCts.IsCancellationRequested)
        {
            // Drain timeout exhausted cleanly.
        }
    }

    private async Task ExecuteWorkItemAsync(CorrelatedWorkItem<TItem> workItem, CancellationToken ct)
    {
        var sw = Stopwatch.StartNew();
        var succeeded = true;

        using (CorrelationContext.BeginScope(workItem.CorrelationId))
        using (var activity = PlatformTelemetryMeters.ActivitySource.StartActivity(
            $"queue.{WorkerName}",
            ActivityKind.Consumer,
            workItem.ParentTraceContext))
        {
            activity?.SetTag("correlation_id", workItem.CorrelationId);
            activity?.SetTag("worker.name", WorkerName);

            try
            {
                await ProcessItemAsync(workItem.Payload, workItem.CorrelationId, ct).ConfigureAwait(false);
            }
            catch (OperationCanceledException) when (ct.IsCancellationRequested)
            {
                succeeded = false;
            }
            catch (Exception ex)
            {
                succeeded = false;
                activity?.SetStatus(ActivityStatusCode.Error, ex.Message);
                _logger.LogError(
                    ex,
                    "Queued worker {WorkerName} item execution failed. CorrelationId={CorrelationId}",
                    WorkerName,
                    workItem.CorrelationId);
            }
            finally
            {
                PlatformTelemetryMeters.RecordWorkerExecution(WorkerName, sw.Elapsed.TotalMilliseconds, succeeded);
            }
        }
    }
}
