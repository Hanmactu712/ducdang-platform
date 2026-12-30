using System.Text;
using DucDang.Platform.Hosting.Configuration;
using DucDang.Platform.Hosting.Exports;
using DucDang.Platform.Hosting.Workers;
using DucDang.Platform.Primitives.Application.Admin;
using DucDang.Platform.Primitives.Application.Messaging;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using NSubstitute;

namespace DucDang.Platform.Unit.Tests.Coverage;

public sealed class RuntimeConfigRegistrationAndExportsTests
{
    [Fact]
    public async Task AddKernelKeyedRuntimeConfigInfrastructure_RegistersAndHydrates()
    {
        var provider = new RuntimeConfigOverrideProvider();
        provider.Load();
        var store = Substitute.For<IRuntimeConfigOverrideStore>();
        store.LoadAllAsync(Arg.Any<CancellationToken>()).Returns(
        [
            new ServiceConfigOverride
            {
                Id = Guid.NewGuid(),
                SectionKey = "Demo",
                FieldKey = "Enabled",
                SerializedValue = "true",
                UpdatedAtUtc = DateTimeOffset.UtcNow,
                UpdatedByAdminId = Guid.NewGuid()
            }
        ]);

        var cfg = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?> { ["Demo:Enabled"] = "false" })
            .Build();

        var services = new ServiceCollection();
        services.AddLogging();
        services.AddSingleton(TimeProvider.System);
        services.AddSingleton(Substitute.For<IHostEnvironment>());
        services.AddKeyedSingleton<IRuntimeConfigOverrideStore>("demo", (_, _) => store);
        services.AddKeyedSingleton<IAdminAuditWriter>("demo", (_, _) => Substitute.For<IAdminAuditWriter>());
        services.AddKeyedSingleton<IRuntimeConfigInvalidationDispatcher>("demo", (_, _) => Substitute.For<IRuntimeConfigInvalidationDispatcher>());
        services.AddSingleton<IRuntimeConfigOverrideStore>(store);
        services.AddSingleton<IAdminAuditWriter>(Substitute.For<IAdminAuditWriter>());
        services.AddSingleton<IRuntimeConfigInvalidationDispatcher>(Substitute.For<IRuntimeConfigInvalidationDispatcher>());
        services.AddKernelKeyedRuntimeConfigInfrastructure<DemoCatalog>("demo", cfg, provider, registerUnkeyedDefaults: true);

        await using var sp = services.BuildServiceProvider();
        using var scope = sp.CreateScope();
        scope.ServiceProvider.GetRequiredKeyedService<BoundedAdminExportWriter>("demo").Should().NotBeNull();
        scope.ServiceProvider.GetRequiredKeyedService<RuntimeConfigMutationService>("demo").Should().NotBeNull();
        scope.ServiceProvider.GetRequiredService<RuntimeConfigMutationService>().Should().NotBeNull();

        foreach (var hosted in sp.GetServices<IHostedService>())
        {
            await hosted.StartAsync(CancellationToken.None);
            await hosted.StopAsync(CancellationToken.None);
        }

        provider.TryGet("Demo:Enabled", out var val).Should().BeTrue();
        val.Should().Be("true");
    }

    [Fact]
    public async Task BoundedAdminExportWriter_CoversCsvJsonlAndValidationRejections()
    {
        var audit = Substitute.For<IAdminAuditWriter>();
        var writer = new BoundedAdminExportWriter(audit, TimeProvider.System);
        var now = DateTimeOffset.UtcNow;

        var missingReason = MakeHttpContext(reason: null);
        (await writer.WriteAsync(
            missingReason,
            new BoundedExportRequest("svc", "logs", "csv", now.AddDays(-1), now, Guid.NewGuid(), "c1"),
            1,
            Rows([("=cmd", "ok")]),
            ["col1", "col2"],
            r => [r.A, r.B])).Should().BeFalse();
        missingReason.Response.StatusCode.Should().Be(StatusCodes.Status400BadRequest);

        var badWindow = MakeHttpContext("ops");
        (await writer.WriteAsync(
            badWindow,
            new BoundedExportRequest("svc", "logs", "csv", now.AddDays(-120), now, Guid.NewGuid(), "c2"),
            1,
            Rows([]),
            ["col1"],
            r => [r.A])).Should().BeFalse();

        var tooMany = MakeHttpContext("ops");
        (await writer.WriteAsync(
            tooMany,
            new BoundedExportRequest("svc", "logs", "csv", now.AddDays(-1), now, Guid.NewGuid(), "c3", MaxRowsOverride: 1),
            5,
            Rows([]),
            ["col1"],
            r => [r.A])).Should().BeFalse();

        var badFormat = MakeHttpContext("ops");
        (await writer.WriteAsync(
            badFormat,
            new BoundedExportRequest("svc", "logs", "xml", now.AddDays(-1), now, Guid.NewGuid(), "c4"),
            1,
            Rows([]),
            ["col1"],
            r => [r.A])).Should().BeFalse();

        var csvCtx = MakeHttpContext("export audit");
        var csvOk = await writer.WriteAsync(
            csvCtx,
            new BoundedExportRequest("svc", "logs", "csv", now.AddDays(-1), now, Guid.NewGuid(), "c5"),
            2,
            Rows([("=EVIL", "plain"), ("a,b\"c", "line2")]),
            ["col1", "col2"],
            r => [r.A, r.B]);
        csvOk.Should().BeTrue();
        csvCtx.Response.Body.Position = 0;
        var csvText = await new StreamReader(csvCtx.Response.Body).ReadToEndAsync();
        csvText.Should().Contain("'=EVIL");

        var jsonlCtx = MakeHttpContext("export jsonl");
        var jsonlOk = await writer.WriteAsync(
            jsonlCtx,
            new BoundedExportRequest("svc", "logs", "jsonl", now.AddDays(-1), now, Guid.NewGuid(), "c6"),
            1,
            Rows([("hello", "world")]),
            ["col1", "col2"],
            r => [r.A, r.B]);
        jsonlOk.Should().BeTrue();
        jsonlCtx.Response.Body.Position = 0;
        (await new StreamReader(jsonlCtx.Response.Body).ReadToEndAsync()).Should().Contain("hello");
    }

    [Fact]
    public async Task KernelQueuedWorker_ProcessesEnqueuedItemsAndDrainsOnStop()
    {
        var worker = new RecordingWorker();
        await worker.EnqueueAsync("item-1");
        await worker.EnqueueAsync("item-2");
        await worker.StartAsync(CancellationToken.None);
        await worker.Done.Task.WaitAsync(TimeSpan.FromSeconds(5));
        await worker.StopAsync(CancellationToken.None);
        worker.Items.Should().Equal("item-1", "item-2");
    }

    private static DefaultHttpContext MakeHttpContext(string? reason)
    {
        var ctx = new DefaultHttpContext();
        ctx.Response.Body = new MemoryStream();
        if (reason is not null)
        {
            ctx.Request.Headers[BoundedExportConstants.ReasonHeaderName] = reason;
        }

        return ctx;
    }

    private sealed record RowDto(string A, string B);

    private static async IAsyncEnumerable<RowDto> Rows(IReadOnlyList<(string A, string B)> items)
    {
        await Task.CompletedTask;
        foreach (var item in items)
        {
            yield return new RowDto(item.A, item.B);
        }
    }

    private sealed class DemoCatalog : IRuntimeConfigCatalog
    {
        public string ServiceName => "demo";
        public IReadOnlyList<RuntimeConfigSectionDescriptor> Sections { get; } =
        [
            new("demo", "Demo", "Demo", "Desc",
            [
                new("Enabled", "Enabled", "Flag", RuntimeConfigDataType.Boolean)
            ])
        ];
    }

    private sealed class RecordingWorker() : KernelQueuedWorker<string>(NullLogger.Instance, Options.Create(new Hosting.Hosting.PlatformHostOptions()), capacity: 8)
    {
        public List<string> Items { get; } = [];
        public TaskCompletionSource Done { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        protected override Task ProcessItemAsync(string item, string correlationId, CancellationToken stoppingToken)
        {
            Items.Add(item);
            if (Items.Count == 2)
            {
                Done.TrySetResult();
            }

            return Task.CompletedTask;
        }
    }
}
