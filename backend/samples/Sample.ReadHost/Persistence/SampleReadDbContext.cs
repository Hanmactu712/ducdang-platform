using DucDang.Platform.Hosting.Persistence;
using DucDang.Platform.Primitives.Application.Admin;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Storage;

namespace Sample.ReadHost.Persistence;

/// <summary>
/// Read-side denormalized projection of a sample order updated asynchronously from write events.
/// </summary>
public sealed class SampleOrderProjection
{
    /// <summary>Order identifier.</summary>
    public Guid OrderId { get; set; }

    /// <summary>Human-readable monotonic order number.</summary>
    public long OrderNumber { get; set; }

    /// <summary>Owning customer user identifier.</summary>
    public Guid UserId { get; set; }

    /// <summary>Original exact decimal order amount.</summary>
    public decimal OriginalAmount { get; set; }

    /// <summary>Cumulative refunded exact decimal amount.</summary>
    public decimal RefundedAmount { get; set; }

    /// <summary>Currency code (<c>VND</c>, <c>USD</c>, or <c>USDT</c>).</summary>
    public string Currency { get; set; } = "VND";

    /// <summary>0-decimal rounded VND gross amount.</summary>
    public decimal VndGrossAmount { get; set; }

    /// <summary>0-decimal pre-tax net VND amount.</summary>
    public decimal VndNetAmount { get; set; }

    /// <summary>0-decimal VAT VND amount.</summary>
    public decimal VndVatAmount { get; set; }

    /// <summary>Snapshotted FX rate to VND.</summary>
    public decimal ExchangeRateToVnd { get; set; } = 1m;

    /// <summary>FX rate provider source identifier.</summary>
    public string ExchangeRateSource { get; set; } = "native";

    /// <summary>Statutory VAT tier name.</summary>
    public string VatTier { get; set; } = "Ten";

    /// <summary>Projection lifecycle status (<c>Paid</c>, <c>PartiallyRefunded</c>, or <c>Refunded</c>).</summary>
    public string Status { get; set; } = "Paid";

    /// <summary>UTC creation timestamp.</summary>
    public DateTimeOffset CreatedAtUtc { get; set; }

    /// <summary>UTC last update timestamp.</summary>
    public DateTimeOffset UpdatedAtUtc { get; set; }
}

/// <summary>
/// Read-side denormalized projection of a Vietnam statutory e-invoice record.
/// </summary>
public sealed class SampleInvoiceProjection
{
    /// <summary>E-invoice identifier.</summary>
    public Guid InvoiceId { get; set; }

    /// <summary>Associated order identifier.</summary>
    public Guid OrderId { get; set; }

    /// <summary>Deterministic provider transaction UUID.</summary>
    public string TransactionUuid { get; set; } = string.Empty;

    /// <summary>Document kind (<c>Original</c>, <c>Replacement</c>, or <c>DownwardAdjustment</c>).</summary>
    public string InvoiceKind { get; set; } = "Original";

    /// <summary>Lifecycle status string.</summary>
    public string Status { get; set; } = "Issued";

    /// <summary>Tax authority verification code (<c>Mã cơ quan thuế</c>).</summary>
    public string? TaxAuthorityCode { get; set; }

    /// <summary>Invoice template code (<c>Mẫu số</c>).</summary>
    public string TemplateCode { get; set; } = "1C26TAA";

    /// <summary>Invoice series (<c>Ký hiệu</c>).</summary>
    public string InvoiceSeries { get; set; } = "K26TAA";

    /// <summary>0-decimal VND gross amount.</summary>
    public decimal VndGrossAmount { get; set; }

    /// <summary>0-decimal VND net amount.</summary>
    public decimal VndNetAmount { get; set; }

    /// <summary>0-decimal VND VAT amount.</summary>
    public decimal VndVatAmount { get; set; }

    /// <summary>UTC issuance timestamp.</summary>
    public DateTimeOffset IssuedAtUtc { get; set; }
}

/// <summary>
/// EF Core read-model database context backing <c>Sample.ReadHost</c> GraphQL queries and admin exports.
/// </summary>
public sealed class SampleReadDbContext(DbContextOptions<SampleReadDbContext> options) : DbContext(options)
{
    /// <summary>Isolated PostgreSQL schema for read projections.</summary>
    public const string SchemaName = "sample_read";

    /// <summary>Order read projections.</summary>
    public DbSet<SampleOrderProjection> Orders => Set<SampleOrderProjection>();

    /// <summary>Vietnam e-invoice read projections.</summary>
    public DbSet<SampleInvoiceProjection> Invoices => Set<SampleInvoiceProjection>();

    /// <summary>Append-only administrator audit log entries.</summary>
    public DbSet<AdminAuditEntry> AdminAuditEntries => Set<AdminAuditEntry>();

    /// <summary>Live non-secret runtime configuration overrides.</summary>
    public DbSet<ServiceConfigOverride> ServiceConfigOverrides => Set<ServiceConfigOverride>();

    /// <summary>Monotonic section-level optimistic concurrency state.</summary>
    public DbSet<ServiceConfigSectionState> ServiceConfigSectionStates => Set<ServiceConfigSectionState>();

    /// <inheritdoc />
    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        ArgumentNullException.ThrowIfNull(modelBuilder);
        modelBuilder.HasDefaultSchema(SchemaName);

        modelBuilder.ApplyConfiguration(new AdminAuditEntryEntityConfiguration());
        modelBuilder.ApplyConfiguration(new ServiceConfigOverrideEntityConfiguration());
        modelBuilder.ApplyConfiguration(new ServiceConfigSectionStateEntityConfiguration());

        modelBuilder.Entity<SampleOrderProjection>(b =>
        {
            b.ToTable("order_projections");
            b.HasKey(x => x.OrderId);
            b.HasIndex(x => x.OrderNumber);
            b.HasIndex(x => x.UserId);
            b.Property(x => x.Currency).HasMaxLength(16).IsRequired();
            b.Property(x => x.ExchangeRateSource).HasMaxLength(64).IsRequired();
            b.Property(x => x.VatTier).HasMaxLength(16).IsRequired();
            b.Property(x => x.Status).HasMaxLength(32).IsRequired();
            b.Property(x => x.OriginalAmount).HasPrecision(18, 6);
            b.Property(x => x.RefundedAmount).HasPrecision(18, 6);
            b.Property(x => x.ExchangeRateToVnd).HasPrecision(18, 6);
            b.Property(x => x.VndGrossAmount).HasPrecision(18, 0);
            b.Property(x => x.VndNetAmount).HasPrecision(18, 0);
            b.Property(x => x.VndVatAmount).HasPrecision(18, 0);
        });

        modelBuilder.Entity<SampleInvoiceProjection>(b =>
        {
            b.ToTable("invoice_projections");
            b.HasKey(x => x.InvoiceId);
            b.HasIndex(x => x.OrderId);
            b.HasIndex(x => x.TransactionUuid).IsUnique();
            b.Property(x => x.TransactionUuid).HasMaxLength(128).IsRequired();
            b.Property(x => x.InvoiceKind).HasMaxLength(32).IsRequired();
            b.Property(x => x.Status).HasMaxLength(32).IsRequired();
            b.Property(x => x.TaxAuthorityCode).HasMaxLength(64);
            b.Property(x => x.TemplateCode).HasMaxLength(64).IsRequired();
            b.Property(x => x.InvoiceSeries).HasMaxLength(64).IsRequired();
            b.Property(x => x.VndGrossAmount).HasPrecision(18, 0);
            b.Property(x => x.VndNetAmount).HasPrecision(18, 0);
            b.Property(x => x.VndVatAmount).HasPrecision(18, 0);
        });

        base.OnModelCreating(modelBuilder);
    }
}

/// <summary>
/// Registers <see cref="SampleReadDbContext"/> in PostgreSQL mode (Docker) or InMemory mode (zero-Docker).
/// </summary>
public static class SampleReadPersistenceExtensions
{
    /// <summary>Registers the read-host EF Core context.</summary>
    public static IServiceCollection AddSampleReadPersistence(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configuration);

        var connectionString = configuration.GetConnectionString("DefaultConnection");
        var usePostgres = !string.IsNullOrWhiteSpace(connectionString)
            && !connectionString.Contains("DataSource=", StringComparison.OrdinalIgnoreCase);

        if (usePostgres)
        {
            services.AddDbContext<SampleReadDbContext>(options =>
                options.UseNpgsql(connectionString, npgsql =>
                    npgsql.MigrationsHistoryTable("__ef_migrations_history", SampleReadDbContext.SchemaName)));
        }
        else
        {
            var dbName = configuration["Sample:InMemoryDatabaseName"] ?? "sample-read-db";
            services.AddDbContext<SampleReadDbContext>(options => options.UseInMemoryDatabase(dbName));
        }

        return services;
    }

    /// <summary>
    /// Ensures read schema exists and optionally runs idempotent initial data seeding.
    /// Production services should use EF migrations + Stage-1 <c>--migrate-only</c>.
    /// </summary>
    public static async Task EnsureReadSchemaAndSeedAsync(
        IServiceProvider services,
        IConfiguration configuration,
        CancellationToken ct = default)
    {
        await using var scope = services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<SampleReadDbContext>();
        var logger = scope.ServiceProvider.GetRequiredService<ILoggerFactory>().CreateLogger("Sample.ReadHost.Schema");

        if (!db.Database.IsRelational())
        {
            await db.Database.EnsureCreatedAsync(ct).ConfigureAwait(false);
        }
        else if (configuration.GetValue("Sample:AutoCreateSchema", true))
        {
            // EnsureCreatedAsync skips creation when another service's schema already has tables in the shared DB.
            await db.Database.ExecuteSqlRawAsync("CREATE SCHEMA IF NOT EXISTS \"sample_read\";", ct).ConfigureAwait(false);
            if (!await TableExistsAsync(db, SampleReadDbContext.SchemaName, "order_projections", ct).ConfigureAwait(false))
            {
                var creator = db.Database.GetService<IRelationalDatabaseCreator>();
                await creator.CreateTablesAsync(ct).ConfigureAwait(false);
            }

            logger.LogInformation("Ensured PostgreSQL schema '{Schema}' exists for Sample.ReadHost.", SampleReadDbContext.SchemaName);
        }

        if (configuration.GetValue("Sample:SeedInitialData", true))
        {
            var timeProvider = scope.ServiceProvider.GetService<TimeProvider>() ?? TimeProvider.System;
            await SampleReadDataSeeder.SeedAsync(db, timeProvider, logger, ct).ConfigureAwait(false);
        }
    }

    private static async Task<bool> TableExistsAsync(
        DbContext db,
        string schemaName,
        string tableName,
        CancellationToken ct)
    {
        var conn = db.Database.GetDbConnection();
        var shouldClose = conn.State != System.Data.ConnectionState.Open;
        if (shouldClose)
        {
            await conn.OpenAsync(ct).ConfigureAwait(false);
        }

        try
        {
            await using var cmd = conn.CreateCommand();
            cmd.CommandText = "SELECT EXISTS (SELECT 1 FROM information_schema.tables WHERE table_schema = @schema AND table_name = @table);";
            var schemaParam = cmd.CreateParameter();
            schemaParam.ParameterName = "@schema";
            schemaParam.Value = schemaName;
            cmd.Parameters.Add(schemaParam);

            var tableParam = cmd.CreateParameter();
            tableParam.ParameterName = "@table";
            tableParam.Value = tableName;
            cmd.Parameters.Add(tableParam);

            return await cmd.ExecuteScalarAsync(ct).ConfigureAwait(false) is true;
        }
        finally
        {
            if (shouldClose && conn.State == System.Data.ConnectionState.Open)
            {
                await conn.CloseAsync().ConfigureAwait(false);
            }
        }
    }
}
