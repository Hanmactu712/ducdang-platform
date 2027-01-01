using DucDang.Platform.Accounting.Vietnam.Domain;
using DucDang.Platform.Accounting.Vietnam.Persistence;
using DucDang.Platform.Hosting.Idempotency;
using DucDang.Platform.Hosting.Persistence;
using DucDang.Platform.Primitives.Application.Admin;
using DucDang.Platform.Primitives.Application.Idempotency;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Storage;

namespace Sample.WriteHost.Persistence;

/// <summary>
/// Persisted sample order snapshot backing refund validation and CQRS event publishing.
/// </summary>
public sealed class SampleOrderRecord
{
    /// <summary>Order identifier.</summary>
    public Guid OrderId { get; set; }

    /// <summary>Human-readable monotonic order number.</summary>
    public long OrderNumber { get; set; }

    /// <summary>Owning user identifier.</summary>
    public Guid UserId { get; set; }

    /// <summary>Exact decimal original order amount.</summary>
    public decimal OriginalAmount { get; set; }

    /// <summary>Cumulative refunded exact decimal amount.</summary>
    public decimal RefundedAmount { get; set; }

    /// <summary>Order currency code.</summary>
    public string Currency { get; set; } = "VND";

    /// <summary>0-decimal VND gross amount.</summary>
    public decimal VndGrossAmount { get; set; }

    /// <summary>0-decimal VND net amount.</summary>
    public decimal VndNetAmount { get; set; }

    /// <summary>0-decimal VND VAT amount.</summary>
    public decimal VndVatAmount { get; set; }

    /// <summary>Snapshotted FX rate to VND.</summary>
    public decimal ExchangeRateToVnd { get; set; } = 1m;

    /// <summary>FX provider source identifier.</summary>
    public string ExchangeRateSource { get; set; } = "native";

    /// <summary>Statutory VAT tier name.</summary>
    public string VatTier { get; set; } = nameof(VietnamVatTier.Ten);

    /// <summary>Gateway transaction reference (sandbox).</summary>
    public string GatewayTransactionId { get; set; } = string.Empty;

    /// <summary>UTC creation timestamp.</summary>
    public DateTimeOffset CreatedAtUtc { get; set; }
}

/// <summary>
/// Persisted snapshot for <c>GenericLedgerAccount</c> two-phase hold/settle demonstrations.
/// </summary>
public sealed class SampleLedgerAccountRecord
{
    /// <summary>Account identifier.</summary>
    public Guid AccountId { get; set; }

    /// <summary>Owning user identifier.</summary>
    public Guid OwnerUserId { get; set; }

    /// <summary>Currency or unit code.</summary>
    public string Currency { get; set; } = "VND";

    /// <summary>Exact decimal total balance.</summary>
    public decimal Balance { get; set; }

    /// <summary>Monotonic optimistic concurrency version.</summary>
    public long SyncVersion { get; set; } = 1;
}

/// <summary>
/// Persisted active hold reservation against a <see cref="SampleLedgerAccountRecord"/>.
/// </summary>
public sealed class SampleLedgerHoldRecord
{
    /// <summary>Hold identifier.</summary>
    public Guid HoldId { get; set; }

    /// <summary>Target ledger account identifier.</summary>
    public Guid AccountId { get; set; }

    /// <summary>Reserved exact decimal amount.</summary>
    public decimal Amount { get; set; }

    /// <summary>Hold status (<c>Active</c>, <c>Settled</c>, or <c>Released</c>).</summary>
    public string Status { get; set; } = "Active";

    /// <summary>Hold lease expiry timestamp (UTC).</summary>
    public DateTimeOffset ExpiresAtUtc { get; set; }
}

/// <summary>
/// Reference EF Core database context demonstrating PostgreSQL (and zero-Docker InMemory) persistence for
/// reusable <see cref="HttpIdempotencyRecord"/>, <see cref="AccountingEntry"/>, <see cref="EInvoiceRecord"/>,
/// <see cref="AdminAuditEntry"/>, <see cref="ServiceConfigOverride"/>, and <see cref="ServiceConfigSectionState"/> models.
/// </summary>
public sealed class SampleWriteDbContext(DbContextOptions<SampleWriteDbContext> options) : DbContext(options)
{
    /// <summary>Schema isolating all sample write-host tables.</summary>
    public const string SchemaName = "sample_write";

    /// <summary>Durable HTTP <c>Idempotency-Key</c> records.</summary>
    public DbSet<HttpIdempotencyRecord> HttpIdempotencyRecords => Set<HttpIdempotencyRecord>();

    /// <summary>Immutable 10-year accounting journal entries.</summary>
    public DbSet<AccountingEntry> AccountingEntries => Set<AccountingEntry>();

    /// <summary>Zero-PII Vietnam e-invoice records.</summary>
    public DbSet<EInvoiceRecord> EInvoiceRecords => Set<EInvoiceRecord>();

    /// <summary>Append-only administrator audit log entries.</summary>
    public DbSet<AdminAuditEntry> AdminAuditEntries => Set<AdminAuditEntry>();

    /// <summary>Live non-secret runtime configuration overrides.</summary>
    public DbSet<ServiceConfigOverride> ServiceConfigOverrides => Set<ServiceConfigOverride>();

    /// <summary>Monotonic section-level optimistic concurrency state.</summary>
    public DbSet<ServiceConfigSectionState> ServiceConfigSectionStates => Set<ServiceConfigSectionState>();

    /// <summary>Sample payment order snapshots.</summary>
    public DbSet<SampleOrderRecord> Orders => Set<SampleOrderRecord>();

    /// <summary>Sample generic ledger accounts.</summary>
    public DbSet<SampleLedgerAccountRecord> LedgerAccounts => Set<SampleLedgerAccountRecord>();

    /// <summary>Sample two-phase ledger holds.</summary>
    public DbSet<SampleLedgerHoldRecord> LedgerHolds => Set<SampleLedgerHoldRecord>();

    /// <inheritdoc />
    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        ArgumentNullException.ThrowIfNull(modelBuilder);
        modelBuilder.HasDefaultSchema(SchemaName);

        modelBuilder.ApplyConfiguration(new HttpIdempotencyRecordEntityConfiguration());
        modelBuilder.ApplyConfiguration(new AdminAuditEntryEntityConfiguration());
        modelBuilder.ApplyConfiguration(new ServiceConfigOverrideEntityConfiguration());
        modelBuilder.ApplyConfiguration(new ServiceConfigSectionStateEntityConfiguration());

        modelBuilder.Entity<AccountingEntry>(b =>
        {
            b.ToTable("accounting_entries");
            b.HasKey(x => x.Id);
            b.HasIndex(x => x.OrderId);
            b.Property(x => x.Provider).HasMaxLength(64).IsRequired();
            b.Property(x => x.OriginalCurrency).HasMaxLength(16).IsRequired();
            b.Property(x => x.ExchangeRateSource).HasMaxLength(64).IsRequired();
            b.Property(x => x.OriginalAmount).HasPrecision(18, 6);
            b.Property(x => x.ExchangeRateToVnd).HasPrecision(18, 6);
            b.Property(x => x.VndGrossAmount).HasPrecision(18, 0);
            b.Property(x => x.VndNetAmount).HasPrecision(18, 0);
            b.Property(x => x.VndVatAmount).HasPrecision(18, 0);
        });

        modelBuilder.Entity<EInvoiceRecord>(b =>
        {
            b.ToTable("einvoice_records");
            b.HasKey(x => x.Id);
            b.HasIndex(x => x.OrderId);
            b.HasIndex(x => x.TransactionUuid).IsUnique();
            b.Property(x => x.TransactionUuid).HasMaxLength(128).IsRequired();
            b.Property(x => x.ProviderName).HasMaxLength(64).IsRequired();
            b.Property(x => x.TemplateCode).HasMaxLength(64).IsRequired();
            b.Property(x => x.InvoiceSeries).HasMaxLength(64).IsRequired();
            b.Property(x => x.CorporateTaxCode).HasMaxLength(32);
            b.Property(x => x.VndGrossAmount).HasPrecision(18, 0);
            b.Property(x => x.VndNetAmount).HasPrecision(18, 0);
            b.Property(x => x.VndVatAmount).HasPrecision(18, 0);
            b.Property(x => x.ExchangeRateToVnd).HasPrecision(18, 6);
        });

        modelBuilder.Entity<SampleOrderRecord>(b =>
        {
            b.ToTable("sample_orders");
            b.HasKey(x => x.OrderId);
            b.HasIndex(x => x.OrderNumber);
            b.Property(x => x.Currency).HasMaxLength(16).IsRequired();
            b.Property(x => x.ExchangeRateSource).HasMaxLength(64).IsRequired();
            b.Property(x => x.VatTier).HasMaxLength(16).IsRequired();
            b.Property(x => x.GatewayTransactionId).HasMaxLength(128).IsRequired();
            b.Property(x => x.OriginalAmount).HasPrecision(18, 6);
            b.Property(x => x.RefundedAmount).HasPrecision(18, 6);
            b.Property(x => x.ExchangeRateToVnd).HasPrecision(18, 6);
            b.Property(x => x.VndGrossAmount).HasPrecision(18, 0);
            b.Property(x => x.VndNetAmount).HasPrecision(18, 0);
            b.Property(x => x.VndVatAmount).HasPrecision(18, 0);
        });

        modelBuilder.Entity<SampleLedgerAccountRecord>(b =>
        {
            b.ToTable("sample_ledger_accounts");
            b.HasKey(x => x.AccountId);
            b.Property(x => x.Currency).HasMaxLength(16).IsRequired();
            b.Property(x => x.Balance).HasPrecision(18, 6);
            b.Property(x => x.SyncVersion).IsConcurrencyToken();
        });

        modelBuilder.Entity<SampleLedgerHoldRecord>(b =>
        {
            b.ToTable("sample_ledger_holds");
            b.HasKey(x => x.HoldId);
            b.HasIndex(x => x.AccountId);
            b.Property(x => x.Status).HasMaxLength(32).IsRequired();
            b.Property(x => x.Amount).HasPrecision(18, 6);
        });

        base.OnModelCreating(modelBuilder);
    }
}

/// <summary>
/// EF Core implementation of <see cref="IAccountingEntryStore"/> and <see cref="IEInvoiceRecordStore"/>
/// backed by <see cref="SampleWriteDbContext"/>.
/// </summary>
/// <param name="db">Scoped sample write database context.</param>
public sealed class EfSampleAccountingAndEInvoiceStore(SampleWriteDbContext db) : IAccountingEntryStore, IEInvoiceRecordStore
{
    /// <inheritdoc />
    public async Task SaveAsync(AccountingEntry entry, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(entry);
        var exists = await db.AccountingEntries.AnyAsync(x => x.Id == entry.Id, ct).ConfigureAwait(false);
        if (exists)
        {
            db.AccountingEntries.Update(entry);
        }
        else
        {
            db.AccountingEntries.Add(entry);
        }

        await db.SaveChangesAsync(ct).ConfigureAwait(false);
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<AccountingEntry>> GetEntriesByOrderAsync(Guid orderId, CancellationToken ct = default) =>
        await db.AccountingEntries.AsNoTracking()
            .Where(x => x.OrderId == orderId)
            .OrderBy(x => x.OccurredAtUtc)
            .ToListAsync(ct)
            .ConfigureAwait(false);

    /// <inheritdoc />
    public async Task SaveAsync(EInvoiceRecord record, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(record);
        var exists = await db.EInvoiceRecords.AnyAsync(x => x.Id == record.Id, ct).ConfigureAwait(false);
        if (exists)
        {
            db.EInvoiceRecords.Update(record);
        }
        else
        {
            db.EInvoiceRecords.Add(record);
        }

        await db.SaveChangesAsync(ct).ConfigureAwait(false);
    }

    /// <inheritdoc />
    public Task<EInvoiceRecord?> GetByTransactionUuidAsync(string transactionUuid, CancellationToken ct = default) =>
        db.EInvoiceRecords.AsNoTracking()
            .FirstOrDefaultAsync(x => x.TransactionUuid == transactionUuid, ct);

    /// <inheritdoc />
    public async Task<IReadOnlyList<EInvoiceRecord>> GetInvoicesByOrderAsync(Guid orderId, CancellationToken ct = default) =>
        await db.EInvoiceRecords.AsNoTracking()
            .Where(x => x.OrderId == orderId)
            .OrderBy(x => x.SyncVersion)
            .ToListAsync(ct)
            .ConfigureAwait(false);
}

/// <summary>
/// Registers <see cref="SampleWriteDbContext"/> using PostgreSQL when <c>ConnectionStrings:DefaultConnection</c>
/// points to Postgres, or EF Core InMemory for zero-Docker runs and tests.
/// </summary>
public static class SampleWritePersistenceExtensions
{
    /// <summary>Registers write-host EF Core database context, idempotency store, and accounting stores.</summary>
    public static IServiceCollection AddSampleWritePersistence(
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
            services.AddDbContext<SampleWriteDbContext>(options =>
                options.UseNpgsql(connectionString, npgsql =>
                    npgsql.MigrationsHistoryTable("__ef_migrations_history", SampleWriteDbContext.SchemaName)));
        }
        else
        {
            var dbName = configuration["Sample:InMemoryDatabaseName"] ?? "sample-write-db";
            services.AddDbContext<SampleWriteDbContext>(options => options.UseInMemoryDatabase(dbName));
        }

        services.AddScoped<IHttpIdempotencyStore, EfCoreHttpIdempotencyStore<SampleWriteDbContext>>();
        services.AddScoped<IHttpIdempotencyExecutionContext, HttpIdempotencyExecutionContext>();
        services.AddScoped<EfSampleAccountingAndEInvoiceStore>();
        services.AddScoped<IAccountingEntryStore>(sp => sp.GetRequiredService<EfSampleAccountingAndEInvoiceStore>());
        services.AddScoped<IEInvoiceRecordStore>(sp => sp.GetRequiredService<EfSampleAccountingAndEInvoiceStore>());
        return services;
    }

    /// <summary>
    /// Bootstraps the sample write database schema for Docker/dev runs without pre-generated EF migrations.
    /// Production services should use <c>profile.MigrateEfCoreWithAdvisoryLock&lt;TDbContext&gt;(...)</c>
    /// and Stage-1 <c>--migrate-only</c> instead.
    /// </summary>
    public static async Task EnsureSampleWriteSchemaAsync(
        IServiceProvider services,
        IConfiguration configuration,
        CancellationToken ct = default)
    {
        await using var scope = services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<SampleWriteDbContext>();
        var logger = scope.ServiceProvider.GetRequiredService<ILoggerFactory>().CreateLogger("Sample.WriteHost.Schema");

        if (!db.Database.IsRelational())
        {
            await db.Database.EnsureCreatedAsync(ct).ConfigureAwait(false);
            return;
        }

        if (configuration.GetValue("Sample:AutoCreateSchema", true))
        {
            // EnsureCreatedAsync skips creation when another service's schema already has tables in the shared DB.
            await db.Database.ExecuteSqlRawAsync("CREATE SCHEMA IF NOT EXISTS \"sample_write\";", ct).ConfigureAwait(false);
            if (!await TableExistsAsync(db, SampleWriteDbContext.SchemaName, "service_config_overrides", ct).ConfigureAwait(false))
            {
                var creator = db.Database.GetService<IRelationalDatabaseCreator>();
                await creator.CreateTablesAsync(ct).ConfigureAwait(false);
            }

            logger.LogInformation("Ensured PostgreSQL schema '{Schema}' exists for Sample.WriteHost.", SampleWriteDbContext.SchemaName);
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
