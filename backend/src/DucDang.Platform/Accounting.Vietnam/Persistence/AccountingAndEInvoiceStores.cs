using System.Collections.Concurrent;
using DucDang.Platform.Accounting.Vietnam.Domain;

namespace DucDang.Platform.Accounting.Vietnam.Persistence;

/// <summary>
/// Store-agnostic persistence port for immutable 10-year <see cref="AccountingEntry"/> records.
/// </summary>
/// <remarks>
/// Keeps <c>DucDang.Platform.Accounting.Vietnam</c> free of EF Core and Marten dependencies.
/// </remarks>
public interface IAccountingEntryStore
{
    /// <summary>Persists or updates an accounting journal entry.</summary>
    /// <param name="entry">Entry to persist.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>Task completing once saved.</returns>
    Task SaveAsync(AccountingEntry entry, CancellationToken ct = default);

    /// <summary>Lists all accounting entries for <paramref name="orderId"/>.</summary>
    /// <param name="orderId">Order identifier.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>Read-only list of entries.</returns>
    Task<IReadOnlyList<AccountingEntry>> GetEntriesByOrderAsync(Guid orderId, CancellationToken ct = default);
}

/// <summary>
/// Store-agnostic persistence port for Zero-PII <see cref="EInvoiceRecord"/> documents with atomic lookup by <c>transactionUuid</c>.
/// </summary>
/// <remarks>
/// Part of the unified <c>DucDang.Platform</c> library.
/// </remarks>
public interface IEInvoiceRecordStore
{
    /// <summary>Persists or updates an e-invoice record.</summary>
    /// <param name="record">Record to save.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>Task completing once saved.</returns>
    Task SaveAsync(EInvoiceRecord record, CancellationToken ct = default);

    /// <summary>Retrieves an e-invoice by deterministic <paramref name="transactionUuid"/>.</summary>
    /// <param name="transactionUuid">Deterministic transaction UUID.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>Matching record or <see langword="null"/>.</returns>
    Task<EInvoiceRecord?> GetByTransactionUuidAsync(string transactionUuid, CancellationToken ct = default);

    /// <summary>Lists all e-invoice records associated with <paramref name="orderId"/>.</summary>
    /// <param name="orderId">Order identifier.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>Read-only list of records.</returns>
    Task<IReadOnlyList<EInvoiceRecord>> GetInvoicesByOrderAsync(Guid orderId, CancellationToken ct = default);
}

/// <summary>
/// Thread-safe in-memory <see cref="IAccountingEntryStore"/> and <see cref="IEInvoiceRecordStore"/> for unit tests and sandbox apps.
/// </summary>
/// <remarks>
/// Part of the unified <c>DucDang.Platform</c> library.
/// </remarks>
public sealed class InMemoryAccountingAndEInvoiceStore : IAccountingEntryStore, IEInvoiceRecordStore
{
    private readonly ConcurrentDictionary<Guid, AccountingEntry> _entries = new();
    private readonly ConcurrentDictionary<Guid, EInvoiceRecord> _invoices = new();

    /// <inheritdoc />
    public Task SaveAsync(AccountingEntry entry, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(entry);
        _entries[entry.Id] = entry;
        return Task.CompletedTask;
    }

    /// <inheritdoc />
    public Task<IReadOnlyList<AccountingEntry>> GetEntriesByOrderAsync(Guid orderId, CancellationToken ct = default)
    {
        IReadOnlyList<AccountingEntry> result = _entries.Values.Where(e => e.OrderId == orderId).ToList();
        return Task.FromResult(result);
    }

    /// <inheritdoc />
    public Task SaveAsync(EInvoiceRecord record, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(record);
        _invoices[record.Id] = record;
        return Task.CompletedTask;
    }

    /// <inheritdoc />
    public Task<EInvoiceRecord?> GetByTransactionUuidAsync(string transactionUuid, CancellationToken ct = default)
    {
        var match = _invoices.Values.FirstOrDefault(i => string.Equals(i.TransactionUuid, transactionUuid, StringComparison.Ordinal));
        return Task.FromResult(match);
    }

    /// <inheritdoc />
    public Task<IReadOnlyList<EInvoiceRecord>> GetInvoicesByOrderAsync(Guid orderId, CancellationToken ct = default)
    {
        IReadOnlyList<EInvoiceRecord> result = _invoices.Values.Where(i => i.OrderId == orderId).ToList();
        return Task.FromResult(result);
    }
}
