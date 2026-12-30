using DucDang.Platform.Hosting.Cli;
using DucDang.Platform.Primitives.Application.Cli;

namespace DucDang.Platform.Hosting.Tests.Cli;

/// <summary>
/// Verifies two-stage CLI command dispatch independent of <c>--environment</c> flag ordering
/// and fixed 4-step migration execution ordering.
/// </summary>
/// <remarks>
/// Part of the unified <c>DucDang.Platform</c> library.
/// </remarks>
public sealed class HostCliCommandRegistryTests
{
    private sealed class RecordingMigrationStep(string name, MigrationStepOrder order, List<string> log) : IMigrationStep
    {
        public string Name => name;
        public MigrationStepOrder Order => order;

        public Task ExecuteAsync(string migrationConnectionString, string schemaName, CancellationToken ct = default)
        {
            log.Add($"{(int)order}:{name}:{schemaName}");
            return Task.CompletedTask;
        }
    }

    private sealed class StubCommand(HostCliCommandStage stage, string[] verbs, int exitCode, List<string> invoked) : IHostCliCommand
    {
        public HostCliCommandStage Stage => stage;
        public IReadOnlyList<string> Verbs => verbs;

        public Task<int> ExecuteAsync(string[] args, IServiceProvider? serviceProvider, CancellationToken ct = default)
        {
            invoked.Add(string.Join(" ", verbs));
            return Task.FromResult(exitCode);
        }
    }

    [Theory]
    [InlineData("--migrate-only")]
    [InlineData("--environment", "Production", "--migrate-only")]
    [InlineData("migrate", "--environment", "Staging")]
    [InlineData("--environment=Production", "reconcile-streams")]
    public async Task Registry_InterceptsStage1Commands_IndependentOfEnvironmentFlagOrder(params string[] args)
    {
        var invoked = new List<string>();
        var registry = new HostCliCommandRegistry();
        registry.Register(new StubCommand(HostCliCommandStage.PreBoot, ["--migrate-only", "migrate"], 0, invoked));
        registry.Register(new StubCommand(HostCliCommandStage.PreBoot, ["reconcile-streams"], 0, invoked));
        registry.Register(new StubCommand(HostCliCommandStage.HostInitialized, ["resync-catalog"], 0, invoked));

        var matched = registry.TryMatch(args, HostCliCommandStage.PreBoot, out var command);
        matched.Should().BeTrue();
        command.Should().NotBeNull();

        var exitCode = await command!.ExecuteAsync(args, serviceProvider: null);
        exitCode.Should().Be(0);
        invoked.Should().ContainSingle();
    }

    [Fact]
    public async Task Registry_MatchesStage2Commands_AndFallsBackWhenUnmatched()
    {
        var invoked = new List<string>();
        var fallbackInvoked = false;
        var registry = new HostCliCommandRegistry();
        registry.Register(new StubCommand(HostCliCommandStage.HostInitialized, ["resync-catalog"], 0, invoked));
        registry.SetFallback(HostCliCommandStage.HostInitialized, (_, _) =>
        {
            fallbackInvoked = true;
            return Task.FromResult(7);
        });

        registry.TryMatch(["resync-catalog"], HostCliCommandStage.PreBoot, out _).Should().BeFalse();

        var stage2 = await registry.TryExecuteStageAsync(["resync-catalog"], HostCliCommandStage.HostInitialized, null);
        stage2.Should().Be(0);
        invoked.Should().Equal("resync-catalog");

        var fallback = await registry.TryExecuteStageAsync(["describe"], HostCliCommandStage.HostInitialized, null);
        fallback.Should().Be(7);
        fallbackInvoked.Should().BeTrue();
    }

    [Fact]
    public async Task PreBootMigrationExecutor_ExecutesStepsInFixedOrder()
    {
        var log = new List<string>();
        var steps = new IMigrationStep[]
        {
            new RecordingMigrationStep("verify", MigrationStepOrder.Verification, log),
            new RecordingMigrationStep("messaging", MigrationStepOrder.MessagingStore, log),
            new RecordingMigrationStep("schema", MigrationStepOrder.SchemaAndExtensions, log),
            new RecordingMigrationStep("app", MigrationStepOrder.ApplicationStore, log)
        };

        var lockAcquired = false;
        var executor = new PreBootMigrationExecutor(steps, async (_, schema, run, ct) =>
        {
            lockAcquired = true;
            schema.Should().Be("ledger");
            await run(ct);
        });
        var exit = await executor.ExecuteAsync("Host=fake;Database=fake", "ledger");

        exit.Should().Be(0);
        lockAcquired.Should().BeTrue();
        log.Should().Equal(
            "10:schema:ledger",
            "20:app:ledger",
            "30:messaging:ledger",
            "40:verify:ledger");
    }

    [Fact]
    public async Task PreBootMigrationExecutor_FailsNonZero_WhenConnectionStringMissing()
    {
        var executor = new PreBootMigrationExecutor([], advisoryLockRunner: null);
        var exit = await executor.ExecuteAsync(string.Empty, "ledger");
        exit.Should().NotBe(0);
    }
}
