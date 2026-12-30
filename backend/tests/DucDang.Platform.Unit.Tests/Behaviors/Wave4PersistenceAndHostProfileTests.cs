using DucDang.Platform.Accounting.Vietnam.Domain;
using DucDang.Platform.Accounting.Vietnam.Persistence;
using DucDang.Platform.Hosting.Hosting;
using DucDang.Platform.Hosting.Idempotency;
using DucDang.Platform.Hosting.Persistence;
using DucDang.Platform.Primitives.Application.Admin;
using DucDang.Platform.Primitives.Application.Idempotency;
using Microsoft.EntityFrameworkCore;

namespace DucDang.Platform.Unit.Tests.Coverage;

public sealed class Wave4PersistenceAndHostProfileTests
{
    [Fact]
    public void EntityConfigurations_BuildValidEfCoreModel()
    {
        var modelBuilder = new ModelBuilder();
        modelBuilder.ApplyConfiguration(new AdminAuditEntryEntityConfiguration());
        modelBuilder.ApplyConfiguration(new ServiceConfigOverrideEntityConfiguration());
        modelBuilder.ApplyConfiguration(new ServiceConfigSectionStateEntityConfiguration());
        modelBuilder.ApplyConfiguration(new HttpIdempotencyRecordEntityConfiguration());

        var model = modelBuilder.FinalizeModel();
        model.FindEntityType(typeof(AdminAuditEntry)).Should().NotBeNull();
        model.FindEntityType(typeof(ServiceConfigOverride)).Should().NotBeNull();
        model.FindEntityType(typeof(ServiceConfigSectionState)).Should().NotBeNull();
        model.FindEntityType(typeof(HttpIdempotencyRecord)).Should().NotBeNull();
    }

    [Fact]
    public void PlatformHostProfile_ExposesExpectedDefaults()
    {
        var profile = new PlatformHostProfile
        {
            ServiceName = "demo-host",
            DatabaseSchema = "demo",
            OpenApiTitle = "Demo API",
            EnableFastEndpoints = false,
            EnableGraphQl = true,
            EnableAdminGraphQl = true,
            EnableFileStorage = true
        };

        profile.ServiceName.Should().Be("demo-host");
        profile.DatabaseSchema.Should().Be("demo");
        profile.OpenApiTitle.Should().Be("Demo API");
        profile.EnableFastEndpoints.Should().BeFalse();
        profile.EnableGraphQl.Should().BeTrue();
        profile.EnableAdminGraphQl.Should().BeTrue();
        profile.EnableFileStorage.Should().BeTrue();
        profile.MigrateEfCoreWithAdvisoryLock<SampleDbContext>("demo").Should().BeSameAs(profile);
        profile.RunStartupMigrationsAsync.Should().NotBeNull();
    }

    [Fact]
    public async Task InMemoryAccountingAndEInvoiceStore_RoundTripsEntriesAndInvoices()
    {
        var store = new InMemoryAccountingAndEInvoiceStore();
        var orderId = Guid.NewGuid();
        var entry = new AccountingEntry
        {
            Id = Guid.NewGuid(),
            OrderId = orderId,
            EntryKind = AccountingEntryKind.Sale,
            OriginalCurrency = "VND",
            OriginalAmount = 100000m,
            ExchangeRateToVnd = 1m,
            VndGrossAmount = 100000m,
            VndVatAmount = 8000m,
            VndNetAmount = 92000m,
            OccurredAtUtc = DateTimeOffset.UtcNow
        };
        await store.SaveAsync(entry);
        (await store.GetEntriesByOrderAsync(orderId)).Should().ContainSingle();

        var invoice = new EInvoiceRecord
        {
            Id = Guid.NewGuid(),
            OrderId = orderId,
            TransactionUuid = "tx-123",
            ProviderName = "sandbox",
            Status = EInvoiceStatus.Issued,
            VndGrossAmount = 100000m,
            VndVatAmount = 8000m,
            VndNetAmount = 92000m,
            ExchangeRateToVnd = 1m
        };
        await store.SaveAsync(invoice);
        (await store.GetByTransactionUuidAsync("tx-123")).Should().NotBeNull();
        (await store.GetInvoicesByOrderAsync(orderId)).Should().ContainSingle();
    }

    private sealed class SampleDbContext(DbContextOptions<SampleDbContext> options) : DbContext(options);
}
