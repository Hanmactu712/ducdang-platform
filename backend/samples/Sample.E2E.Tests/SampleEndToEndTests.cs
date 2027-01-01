using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Xml.Linq;
using DucDang.Platform.Accounting.Vietnam.Domain;
using DucDang.Platform.Accounting.Vietnam.Providers;
using DucDang.Platform.Hosting.Configuration;
using DucDang.Platform.Payments.Adapters;
using DucDang.Platform.Payments.GenericLedger;
using DucDang.Platform.Payments.Iap;
using DucDang.Platform.Primitives.Application.Security;
using DucDang.Platform.Read.GraphQL;
using HotChocolate.Execution;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Sample.Contracts;
using Sample.ReadHost;
using Sample.WriteHost;

namespace Sample.E2E.Tests;

/// <summary>
/// Verifies standalone reference sample isolation, compiled XML docs, domain flows,
/// and end-to-end execution of both <c>Sample.WriteHost</c> and <c>Sample.ReadHost</c>.
/// </summary>
public sealed class SampleEndToEndTests
{
    private static WebApplicationFactory<SampleWriteHostMarker> CreateWriteHostFactory() =>
        new WebApplicationFactory<SampleWriteHostMarker>()
            .WithWebHostBuilder(builder =>
            {
                builder.UseEnvironment("Testing");
                builder.ConfigureAppConfiguration((_, cfg) =>
                {
                    cfg.AddInMemoryCollection(new Dictionary<string, string?>
                    {
                        ["Sample:InMemoryDatabaseName"] = $"sample-write-test-{Guid.NewGuid():N}",
                        ["Messaging:Transport:Provider"] = "Local",
                        ["Storage:StorageRoot"] = Path.Combine(Path.GetTempPath(), $"sample-storage-{Guid.NewGuid():N}"),
                        ["Observability:Metrics:ExportMode"] = "None"
                    });
                });
                builder.ConfigureServices(services => services.AddKernelTestAuthentication());
            });

    private static WebApplicationFactory<SampleReadHostMarker> CreateReadHostFactory() =>
        new WebApplicationFactory<SampleReadHostMarker>()
            .WithWebHostBuilder(builder =>
            {
                builder.UseEnvironment("Testing");
                builder.ConfigureAppConfiguration((_, cfg) =>
                {
                    cfg.AddInMemoryCollection(new Dictionary<string, string?>
                    {
                        ["Sample:InMemoryDatabaseName"] = $"sample-read-test-{Guid.NewGuid():N}",
                        ["Sample:SeedInitialData"] = "true",
                        ["Messaging:Transport:Provider"] = "Local",
                        ["Observability:Metrics:ExportMode"] = "None",
                        ["Authorization:AdminUserIds:0"] = SampleSeedIds.DemoAdminId.ToString("D")
                    });
                });
                builder.ConfigureServices(services =>
                {
                    services.AddKernelTestAuthentication();
                    services.AddSingleton<IFirebaseTokenValidator, SampleTestFirebaseTokenValidator>();
                });
            });

    private sealed class SampleTestFirebaseTokenValidator : IFirebaseTokenValidator
    {
        public Task<FirebaseClaims?> ValidateAsync(string idToken, CancellationToken ct = default)
        {
            if (idToken.StartsWith("fake-admin-token-", StringComparison.OrdinalIgnoreCase))
            {
                return Task.FromResult<FirebaseClaims?>(new FirebaseClaims(
                    SampleSeedIds.DemoAdminId,
                    "firebase-admin-1",
                    "admin@sample.local",
                    IsAnonymous: false,
                    EmailVerified: true));
            }

            return Task.FromResult<FirebaseClaims?>(new FirebaseClaims(
                SampleSeedIds.DemoCustomerId,
                "firebase-user-1",
                "demo@sample.local",
                IsAnonymous: false,
                EmailVerified: true));
        }
    }

    [Fact]
    public void SampleContracts_HasZeroPlatformReferences_AndCompilesXmlDocs()
    {
        var asm = typeof(SampleTopologyCatalog).Assembly;
        var refs = asm.GetReferencedAssemblies().Select(a => a.Name!).ToList();
        refs.Should().NotContain(r => r.StartsWith("Platform.", StringComparison.OrdinalIgnoreCase));

        var xmlPath = Path.Combine(AppContext.BaseDirectory, "Sample.Contracts.xml");
        File.Exists(xmlPath).Should().BeTrue($"Expected XML docs at {xmlPath}.");
        var doc = XDocument.Load(xmlPath);
        doc.Root!.Element("members")!.Elements("member").Should().NotBeEmpty();

        SampleTopologyCatalog.Instance.LogicalEvents.Should().HaveCountGreaterThanOrEqualTo(4);
    }

    [Fact]
    public async Task SampleFlow_ExecutesPaymentPartialRefund_AndSandboxEInvoiceIssuance()
    {
        var catalog = new SampleTopologyCatalog();
        catalog.TryGetChannel(typeof(SampleOrderCreatedIEv1), out var desc).Should().BeTrue();
        catalog.IsAuthorizedPublisher(desc, SampleTopologyCatalog.WriteServiceName, SampleTopologyCatalog.ReadServiceName).Should().BeTrue();
        catalog.IsAuthorizedPublisher(desc, "rogue-svc", SampleTopologyCatalog.ReadServiceName).Should().BeFalse();

        var order = GenericPaymentOrder.Create(GenericPaymentOrderId.New(), Guid.NewGuid(), 110_000m, "VND");
        var gateway = new SandboxPaymentAdapter();
        var refund = await gateway.InitiateRefundAsync(new PaymentRefundRequest(order.Id.Value.ToString("D"), "gw-1", 55_000m, "VND", "partial"));
        refund.Succeeded.Should().BeTrue();
        order.ApplyRefund(refund.RefundedAmount, refund.ProviderRefundRef!, DateTimeOffset.UtcNow).IsSuccess.Should().BeTrue();
        order.RemainingRefundableAmount.Should().Be(55_000m);

        var eInvoice = new SandboxVietnamEInvoiceAdapter();
        var vat = VietnamTaxRules.CalculateVatInclusive(110_000m, VietnamVatTier.Ten);
        var issued = await eInvoice.IssueInvoiceAsync(new EInvoiceIssueRequest(
            $"orig:{order.Id.Value}", vat.GrossVnd, vat.NetVnd, vat.VatVnd, VietnamVatTier.Ten,
            null, null, null, null, null, null));
        issued.Status.Should().Be(EInvoiceStatus.Issued);
        issued.TaxAuthorityCode.Should().StartWith("CQT-SBX-");
    }

    [Fact]
    public async Task WriteHost_Health_FastEndpoints_OrdersIdempotency_AndPartialRefund_Work()
    {
        await using var factory = CreateWriteHostFactory();
        using var client = factory.CreateClient();

        (await client.GetAsync("/health/live")).StatusCode.Should().Be(HttpStatusCode.OK);
        (await client.GetAsync("/health/ready")).StatusCode.Should().Be(HttpStatusCode.OK);

        var pingResp = await client.PostAsJsonAsync("/api/v1/sample/ping", new { message = "hello" });
        pingResp.StatusCode.Should().Be(HttpStatusCode.OK);
        var pingBody = await pingResp.Content.ReadAsStringAsync();
        pingBody.Should().Contain("hello");

        // Missing Idempotency-Key -> 400
        var missingKey = await client.PostAsJsonAsync("/api/v1/sample/orders", new { amount = 110_000m, currency = "VND" });
        missingKey.StatusCode.Should().Be(HttpStatusCode.BadRequest);

        // Create order with Idempotency-Key -> 201
        using var req1 = new HttpRequestMessage(HttpMethod.Post, "/api/v1/sample/orders")
        {
            Content = JsonContent.Create(new { amount = 110_000m, currency = "VND" })
        };
        req1.Headers.Add("Idempotency-Key", "e2e-order-1");
        var resp1 = await client.SendAsync(req1);
        resp1.StatusCode.Should().Be(HttpStatusCode.Created);
        var body1 = await resp1.Content.ReadAsStringAsync();

        using var json1 = JsonDocument.Parse(body1);
        var orderId = json1.RootElement.GetProperty("orderId").GetGuid();
        json1.RootElement.GetProperty("taxAuthorityCode").GetString().Should().StartWith("CQT-SBX-");

        // Replay same key & payload -> identical snapshot
        using var reqReplay = new HttpRequestMessage(HttpMethod.Post, "/api/v1/sample/orders")
        {
            Content = JsonContent.Create(new { amount = 110_000m, currency = "VND" })
        };
        reqReplay.Headers.Add("Idempotency-Key", "e2e-order-1");
        var respReplay = await client.SendAsync(reqReplay);
        respReplay.StatusCode.Should().Be(HttpStatusCode.Created);
        (await respReplay.Content.ReadAsStringAsync()).Should().Be(body1);

        // Reuse same key with different payload -> 422
        using var reqMismatch = new HttpRequestMessage(HttpMethod.Post, "/api/v1/sample/orders")
        {
            Content = JsonContent.Create(new { amount = 220_000m, currency = "VND" })
        };
        reqMismatch.Headers.Add("Idempotency-Key", "e2e-order-1");
        (await client.SendAsync(reqMismatch)).StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);

        // Partial refund
        var refundResp = await client.PostAsJsonAsync($"/api/v1/sample/orders/{orderId}/refunds", new { amount = 55_000m, reason = "partial" });
        refundResp.StatusCode.Should().Be(HttpStatusCode.OK);
        var refundJson = await refundResp.Content.ReadFromJsonAsync<JsonElement>();
        refundJson.GetProperty("remainingRefundableAmount").GetDecimal().Should().Be(55_000m);
        refundJson.GetProperty("entryKind").GetString().Should().Be(nameof(AccountingEntryKind.PartialRefundReversal));
    }

    [Fact]
    public async Task WriteHost_LedgerHolds_WebhookDedup_IapBinding_AndFileRangeRead_Work()
    {
        await using var factory = CreateWriteHostFactory();
        using var client = factory.CreateClient();

        // Ledger account -> hold -> settle
        var acctResp = await client.PostAsJsonAsync("/api/v1/sample/ledger/accounts", new { currency = "VND", initialBalance = 500_000m });
        acctResp.StatusCode.Should().Be(HttpStatusCode.Created);
        var accountId = (await acctResp.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("accountId").GetGuid();

        var holdResp = await client.PostAsJsonAsync("/api/v1/sample/ledger/holds", new { accountId, amount = 100_000m, leaseSeconds = 300 });
        holdResp.StatusCode.Should().Be(HttpStatusCode.Created);
        var holdId = (await holdResp.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("holdId").GetGuid();

        var settleResp = await client.PostAsJsonAsync($"/api/v1/sample/ledger/holds/{holdId}/settle", new { actualAmount = 75_000m });
        settleResp.StatusCode.Should().Be(HttpStatusCode.OK);
        (await settleResp.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("newBalance").GetDecimal().Should().Be(425_000m);

        // Webhook dedup
        var whPayload = new { provider = "Sandbox", eventId = "evt-001", orderId = Guid.NewGuid(), status = "paid" };
        (await (await client.PostAsJsonAsync("/api/v1/sample/webhooks/payments", whPayload)).Content.ReadFromJsonAsync<JsonElement>())
            .GetProperty("duplicate").GetBoolean().Should().BeFalse();
        (await (await client.PostAsJsonAsync("/api/v1/sample/webhooks/payments", whPayload)).Content.ReadFromJsonAsync<JsonElement>())
            .GetProperty("duplicate").GetBoolean().Should().BeTrue();

        // IAP single-user binding
        var bind1 = await client.PostAsJsonAsync("/api/v1/sample/iap/bind", new
        {
            provider = IapProvider.AppleAppStore,
            storeTransactionKey = "orig-tx-999",
            userId = SampleSeedIds.DemoCustomerId,
            productId = "pro.monthly",
            isSubscription = true
        });
        bind1.StatusCode.Should().Be(HttpStatusCode.OK);

        var bindMismatch = await client.PostAsJsonAsync("/api/v1/sample/iap/bind", new
        {
            provider = IapProvider.AppleAppStore,
            storeTransactionKey = "orig-tx-999",
            userId = SampleSeedIds.EnterpriseCustomerId,
            productId = "pro.monthly",
            isSubscription = true
        });
        bindMismatch.StatusCode.Should().Be(HttpStatusCode.Conflict);

        // File storage upload + byte-range download
        var upload = await client.PostAsJsonAsync("/api/v1/sample/files", new
        {
            logicalKey = "receipts/hello.txt",
            content = "DucDang.Platform sample storage payload"
        });
        upload.StatusCode.Should().Be(HttpStatusCode.Created);

        var rangeText = await client.GetStringAsync("/api/v1/sample/files/receipts/hello.txt?offset=0&length=7");
        rangeText.Should().Be("DucDang");
    }

    [Fact]
    public async Task ReadHost_Health_SeededGraphQl_AdminGraphQl_AuditExport_AndNoMutations_Work()
    {
        await using var factory = CreateReadHostFactory();
        using var client = factory.CreateClient();

        (await client.GetAsync("/health/live")).StatusCode.Should().Be(HttpStatusCode.OK);
        (await client.GetAsync("/health/ready")).StatusCode.Should().Be(HttpStatusCode.OK);

        // Validate read-only GraphQL schema has zero Mutation root types
        var resolver = factory.Services.GetRequiredService<IRequestExecutorResolver>();
        var consumerExec = await resolver.GetRequestExecutorAsync();
        GraphQlMutationForbiddenValidator.ValidateNoMutations(consumerExec.Schema);

        // Consumer GraphQL query returns seeded orders and invoices
        using var userReq = new HttpRequestMessage(HttpMethod.Post, "/graphql")
        {
            Content = JsonContent.Create(new
            {
                query = "{ sampleService orders { totalCount nodes { orderNumber currency vndGrossAmount status } } invoices { totalCount nodes { invoiceKind status taxAuthorityCode } } }"
            })
        };
        userReq.Headers.Authorization = new AuthenticationHeaderValue("Bearer", "fake-token-user-1");
        var userResp = await client.SendAsync(userReq);
        userResp.StatusCode.Should().Be(HttpStatusCode.OK);

        var userJson = await userResp.Content.ReadFromJsonAsync<JsonElement>();
        userJson.GetProperty("data").GetProperty("sampleService").GetString().Should().Be(SampleTopologyCatalog.ReadServiceName);
        userJson.GetProperty("data").GetProperty("orders").GetProperty("totalCount").GetInt32().Should().Be(3);
        userJson.GetProperty("data").GetProperty("invoices").GetProperty("totalCount").GetInt32().Should().Be(4);

        // Admin GraphQL query returns serviceInfo + configSections + seeded auditLogs
        using var adminReq = new HttpRequestMessage(HttpMethod.Post, "/graphql/admin")
        {
            Content = JsonContent.Create(new
            {
                query = "{ serviceInfo { serviceName schemaVersion } configSections { sectionKey } auditLogs(page: 1, pageSize: 10) { totalCount items { action } } }"
            })
        };
        adminReq.Headers.Authorization = new AuthenticationHeaderValue("Bearer", "fake-admin-token-1");
        var adminResp = await client.SendAsync(adminReq);
        adminResp.StatusCode.Should().Be(HttpStatusCode.OK);

        var adminJson = await adminResp.Content.ReadFromJsonAsync<JsonElement>();
        adminJson.GetProperty("data").GetProperty("serviceInfo").GetProperty("serviceName").GetString().Should().Be(SampleTopologyCatalog.ReadServiceName);
        adminJson.GetProperty("data").GetProperty("auditLogs").GetProperty("totalCount").GetInt32().Should().Be(3);

        // Bounded CSV audit export endpoint on ReadHost (requires X-Admin-Reason header)
        var fromUtc = Uri.EscapeDataString(DateTimeOffset.UtcNow.AddDays(-30).ToString("O"));
        var toUtc = Uri.EscapeDataString(DateTimeOffset.UtcNow.AddDays(1).ToString("O"));
        using var exportReq = new HttpRequestMessage(HttpMethod.Get, $"/api/v1/admin/exports/audit-logs?fromUtc={fromUtc}&toUtc={toUtc}&format=csv");
        exportReq.Headers.Authorization = new AuthenticationHeaderValue("Bearer", "fake-admin-token-1");
        exportReq.Headers.Add("X-Admin-Reason", "E2E audit export verification");
        var exportResp = await client.SendAsync(exportReq);
        exportResp.StatusCode.Should().Be(HttpStatusCode.OK);
        var csv = await exportResp.Content.ReadAsStringAsync();
        csv.Should().Contain("sample.seed.initialized");
    }
}
