using DucDang.Platform.Hosting.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Npgsql;
using Testcontainers.PostgreSql;

namespace DucDang.Platform.Integration.Tests;

/// <summary>
/// Real PostgreSQL container tests for advisory-lock migrations and DML-only runtime privilege guards.
/// </summary>
public sealed class PostgreSqlMigrationAndPrivilegeTests : IAsyncLifetime
{
    private readonly PostgreSqlContainer _postgres = new PostgreSqlBuilder()
        .WithImage("postgres:16-alpine")
        .Build();

    public Task InitializeAsync() => _postgres.StartAsync();

    public Task DisposeAsync() => _postgres.DisposeAsync().AsTask();

    [Fact]
    public async Task AdvisoryLockMigration_AppliesSchemaAndEnforcesRuntimePrivilegeGuard()
    {
        var adminCs = _postgres.GetConnectionString();
        const string schema = "platform_it";

        await using (var conn = new NpgsqlConnection(adminCs))
        {
            await conn.OpenAsync();
            await using var cmd = new NpgsqlCommand($"""
                CREATE SCHEMA IF NOT EXISTS {schema};
                CREATE ROLE ddp_runtime LOGIN PASSWORD 'runtime-pass-only';
                GRANT USAGE ON SCHEMA {schema} TO ddp_runtime;
                """, conn);
            await cmd.ExecuteNonQueryAsync();
        }

        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["ConnectionStrings:DefaultConnection"] = adminCs
            })
            .Build();

        var services = new ServiceCollection();
        services.AddLogging();
        services.AddDbContext<IntegrationTestDbContext>(opts =>
            opts.UseNpgsql(adminCs, npgsql => npgsql.MigrationsHistoryTable("__EFMigrationsHistory", schema)));
        await using var sp = services.BuildServiceProvider();

        var env = new TestHostEnvironment { EnvironmentName = Environments.Production };
        await KernelDatabaseMigrationRunner.MigrateEfCoreWithAdvisoryLockAsync<IntegrationTestDbContext>(
            sp,
            config,
            env,
            schema);

        var csBuilder = new NpgsqlConnectionStringBuilder(adminCs)
        {
            Username = "ddp_runtime",
            Password = "runtime-pass-only"
        };

        var guard = new KernelDatabasePrivilegeGuard(env);
        var runtimeAct = () => guard.VerifyRuntimePrivilegesAsync(csBuilder.ConnectionString, schema);
        await runtimeAct.Should().NotThrowAsync();

        var adminAct = () => guard.VerifyRuntimePrivilegesAsync(adminCs, schema);
        await adminAct.Should().ThrowAsync<InvalidOperationException>();
    }

    private sealed class IntegrationTestDbContext(DbContextOptions<IntegrationTestDbContext> options) : DbContext(options);

    private sealed class TestHostEnvironment : IHostEnvironment
    {
        public string EnvironmentName { get; set; } = Environments.Production;
        public string ApplicationName { get; set; } = "DucDang.Platform.Integration.Tests";
        public string ContentRootPath { get; set; } = AppContext.BaseDirectory;
        public Microsoft.Extensions.FileProviders.IFileProvider ContentRootFileProvider { get; set; } =
            new Microsoft.Extensions.FileProviders.NullFileProvider();
    }
}
