using DucDang.Platform.Primitives.Application.Cli;

namespace DucDang.Platform.Hosting.Cli;

/// <summary>
/// Ordered two-stage CLI command registry replacing single-delegate host CLI runners.
/// </summary>
/// <remarks>
/// Stage 1 (<see cref="HostCliCommandStage.PreBoot"/>) parses command verbs independent of <c>--environment</c> flag order
/// so <c>--environment Production --migrate-only</c> intercepts before HTTP bind, privilege checks, workers, or brokers start.
/// Stage 2 (<see cref="HostCliCommandStage.HostInitialized"/>) executes operational verbs or falls back (e.g. JasperFx CLI).
/// </remarks>
public sealed class HostCliCommandRegistry
{
    private readonly List<IHostCliCommand> _commands = [];
    private readonly Dictionary<HostCliCommandStage, Func<string[], IServiceProvider?, Task<int>>> _fallbacks = [];

    /// <summary>Registers a named CLI command handler.</summary>
    /// <param name="command">Command instance to register.</param>
    /// <returns>This registry for fluent chaining.</returns>
    public HostCliCommandRegistry Register(IHostCliCommand command)
    {
        ArgumentNullException.ThrowIfNull(command);
        _commands.Add(command);
        return this;
    }

    /// <summary>Sets a fallback handler invoked when no registered command matches a non-flag verb in <paramref name="stage"/>.</summary>
    /// <param name="stage">Target execution stage.</param>
    /// <param name="handler">Fallback delegate returning process exit code.</param>
    /// <returns>This registry for fluent chaining.</returns>
    public HostCliCommandRegistry SetFallback(HostCliCommandStage stage, Func<string[], IServiceProvider?, Task<int>> handler)
    {
        ArgumentNullException.ThrowIfNull(handler);
        _fallbacks[stage] = handler;
        return this;
    }

    /// <summary>Attempts to match a registered command for <paramref name="stage"/> independent of <c>--environment</c> flag ordering.</summary>
    /// <param name="args">Full command-line argument array.</param>
    /// <param name="stage">Execution stage to search.</param>
    /// <param name="command">Matched command when returning <see langword="true"/>.</param>
    /// <returns><see langword="true"/> when a matching command exists.</returns>
    public bool TryMatch(string[] args, HostCliCommandStage stage, out IHostCliCommand? command)
    {
        ArgumentNullException.ThrowIfNull(args);
        var normalizedTokens = ExtractCommandTokens(args);
        foreach (var candidate in _commands)
        {
            if (candidate.Stage != stage)
            {
                continue;
            }

            foreach (var verb in candidate.Verbs)
            {
                if (normalizedTokens.Contains(verb, StringComparer.OrdinalIgnoreCase))
                {
                    command = candidate;
                    return true;
                }
            }
        }

        command = null;
        return false;
    }

    /// <summary>Attempts to execute a matching command or fallback for <paramref name="stage"/>.</summary>
    /// <param name="args">Command-line arguments.</param>
    /// <param name="stage">Stage to execute.</param>
    /// <param name="serviceProvider">Built DI container for Stage 2; <see langword="null"/> for Stage 1.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>Process exit code when handled; <see langword="null"/> when no verb matched.</returns>
    public async Task<int?> TryExecuteStageAsync(
        string[] args,
        HostCliCommandStage stage,
        IServiceProvider? serviceProvider,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(args);

        if (TryMatch(args, stage, out var command) && command is not null)
        {
            return await command.ExecuteAsync(args, serviceProvider, ct).ConfigureAwait(false);
        }

        if (_fallbacks.TryGetValue(stage, out var fallback))
        {
            var tokens = ExtractCommandTokens(args);
            if (tokens.Count > 0 && !tokens[0].StartsWith('-'))
            {
                return await fallback(args, serviceProvider).ConfigureAwait(false);
            }
        }

        return null;
    }

    private static List<string> ExtractCommandTokens(string[] args)
    {
        var tokens = new List<string>(args.Length);
        for (var i = 0; i < args.Length; i++)
        {
            var arg = args[i];
            if (string.IsNullOrWhiteSpace(arg))
            {
                continue;
            }

            if (string.Equals(arg, "--environment", StringComparison.OrdinalIgnoreCase))
            {
                // Skip the paired environment name argument.
                i++;
                continue;
            }

            if (arg.StartsWith("--environment=", StringComparison.OrdinalIgnoreCase)
                || arg.Contains('=', StringComparison.Ordinal))
            {
                continue;
            }

            tokens.Add(arg);
        }

        return tokens;
    }
}
