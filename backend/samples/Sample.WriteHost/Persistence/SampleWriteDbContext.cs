using DucDang.Platform.Accounting.Vietnam.Domain;
using DucDang.Platform.Accounting.Vietnam.Persistence;
using DucDang.Platform.Hosting.Idempotency;
using DucDang.Platform.Primitives.Application.Idempotency;
using Microsoft.EntityFrameworkCore;

namespace Sample.WriteHost.Persistence;

/// <summary>
/// Reference EF Core database context demonstrating PostgreSQL persistence for reusable
/// <see cref="HttpIdempotencyRecord"/>, <see cref="AccountingEntry"/>, and <see cref="EInvoiceRecord"/> models.
/// </summary>
/// <remarks>
/// Used in PostgreSQL mode (<c>samples/docker-compose.yml</c>); zero-Docker runs may select <c>InMemory*Store</c>.
/// </remarks>
public sealed class SampleWriteDbContext(DbContextOptions<SampleWriteDbContext> options) : DbContext(options)
{
    /// <summary>Durable HTTP <c>Idempotency-Key</c> records.</summary>
    public DbSet<HttpIdempotencyRecord> HttpIdempotencyRecords => Set<HttpIdempotencyRecord>();

    /// <summary>Immutable 10-year accounting journal entries.</summary>
    public DbSet<AccountingEntry> AccountingEntries => Set<AccountingEntry>();

    /// <summary>Zero-PII Vietnam e-invoice records.</summary>
    public DbSet<EInvoiceRecord> EInvoiceRecords => Set<EInvoiceRecord>();

    /// <inheritdoc />
    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        ArgumentNullException.ThrowIfNull(modelBuilder);
        modelBuilder.HasDefaultSchema("sample_write");
        modelBuilder.ApplyConfiguration(new HttpIdempotencyRecordEntityConfiguration());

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

        base.OnModelCreating(modelBuilder);
    }
}

/// <summary>
/// EF Core implementation of <see cref="IAccountingEntryStore"/> and <see cref="IEInvoiceRecordStore"/>
/// backed by <see cref="SampleWriteDbContext"/>.
/// </summary>
/// <param name="db">Scoped sample write database context.</param>
/// <remarks>
/// Part of the unified <c>DucDang.Platform</c> library.
/// </remarks>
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
