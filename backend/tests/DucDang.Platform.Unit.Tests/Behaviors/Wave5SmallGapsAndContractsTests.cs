using System.Text.Json;
using DucDang.Platform.Accounting.Vietnam.Domain;
using DucDang.Platform.Accounting.Vietnam.Options;
using DucDang.Platform.Hosting.Configuration;
using DucDang.Platform.Hosting.Hosting;
using DucDang.Platform.Hosting.Security;
using DucDang.Platform.Messaging.Hosting;
using DucDang.Platform.Messaging.Transports;
using DucDang.Platform.Messaging.Transports.Local;
using DucDang.Platform.Messaging.Validation;
using DucDang.Platform.Primitives.Application.Admin;
using DucDang.Platform.Primitives.Application.Configuration;
using DucDang.Platform.Primitives.Application.Messaging;
using DucDang.Platform.Primitives.Application.Security;
using DucDang.Platform.Primitives.Common;
using DucDang.Platform.Primitives.Domain;
using DucDang.Platform.Read.GraphQL;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Hosting;
using NSubstitute;

namespace DucDang.Platform.Unit.Tests.Coverage;

public sealed class Wave5SmallGapsAndContractsTests
{
    [Fact]
    public void AdminAuditMetadata_And_PagedResult_And_Entity_CoverHelpers()
    {
        AdminAuditMetadata.Serialize().Should().BeNull();
        AdminAuditMetadata.Serialize((" ", "v"), ("k", " ")).Should().BeNull();
        var json = AdminAuditMetadata.Serialize(("userId", Guid.Empty.ToString("D")), ("role", "admin"));
        json.Should().Contain("role");

        var uid = Guid.NewGuid();
        var raw = AdminAuditMetadata.Serialize(("target", uid.ToString("D")), ("other", "keep"));
        var scrubbed = AdminAuditMetadata.ScrubIdentifier(raw, uid, "erased-1");
        scrubbed.Should().Contain("erased-1").And.NotContain(uid.ToString("D"));
        AdminAuditMetadata.ScrubIdentifier("not-json-" + uid.ToString("N"), uid, "erased-2")
            .Should().Contain("erased-2");
        AdminAuditMetadata.ScrubIdentifier(null, uid, "p").Should().BeNull();
        AdminAuditMetadata.ScrubIdentifier(raw, Guid.Empty, "p").Should().Be(raw);

        var page = new PagedResult<string>(["a", "b"], TotalCount: 5, Page: 1, PageSize: 2);
        page.TotalPages.Should().Be(3);
        page.HasNextPage.Should().BeTrue();
        page.HasPreviousPage.Should().BeFalse();
        PagedResult<string>.Empty().Items.Should().BeEmpty();

        var id = Guid.NewGuid();
        var entity = new SampleEntity(id);
        var same = new SampleEntity(id);
        var other = new SampleEntity(Guid.NewGuid());
        (entity == same).Should().BeTrue();
        (entity != other).Should().BeTrue();
        entity!.Equals((object?)null).Should().BeFalse();
        entity!.GetHashCode().Should().Be(same.GetHashCode());
    }

    [Fact]
    public void VietnamEInvoiceRuntimeConfigValidator_ValidatesAllFields()
    {
        var opts = new VietnamEInvoiceOptions
        {
            Provider = "Sandbox",
            SellerTaxCode = "0100000000",
            SellerLegalName = "Demo Corp",
            SellerAddress = "Hanoi",
            DefaultLineItemName = "Service",
            DefaultLineItemUnit = "Unit",
            TemplateCode = "1C26TAA",
            InvoiceSeries = "K26TAA",
            DefaultVatTier = VietnamVatTier.Eight,
            TaxTimeZone = "Asia/Ho_Chi_Minh",
            DefaultReplacementCutoffDays = 7,
            FallbackUsdToVndRate = 25000m
        };
        opts.TemplateCode.Should().Be("1C26TAA");

        var validator = new VietnamEInvoiceRuntimeConfigValidator();
        var section = new RuntimeConfigSectionDescriptor("acc", VietnamEInvoiceOptions.SectionName, "EInvoice", "Desc", []);
        var otherSection = new RuntimeConfigSectionDescriptor("acc", "Other", "Other", "Desc", []);
        var templateField = new RuntimeConfigFieldDescriptor("TemplateCode", "Template", "d", RuntimeConfigDataType.String);
        var vatField = new RuntimeConfigFieldDescriptor("DefaultVatTier", "VAT", "d", RuntimeConfigDataType.Enum);
        var unknownField = new RuntimeConfigFieldDescriptor("Other", "Other", "d", RuntimeConfigDataType.String);

        validator.CanValidate(section, templateField).Should().BeTrue();
        validator.CanValidate(otherSection, templateField).Should().BeFalse();

        validator.Validate(section, templateField, JsonSerializer.SerializeToElement("1C26TAA")).IsValid.Should().BeTrue();
        validator.Validate(section, templateField, JsonSerializer.SerializeToElement("")).IsValid.Should().BeFalse();
        validator.Validate(section, vatField, JsonSerializer.SerializeToElement("Eight")).IsValid.Should().BeTrue();
        validator.Validate(section, vatField, JsonSerializer.SerializeToElement("Invalid")).IsValid.Should().BeFalse();
        validator.Validate(section, unknownField, JsonSerializer.SerializeToElement("x")).IsValid.Should().BeTrue();
    }

    [Fact]
    public void EventPayloadRuntimeValidator_CoversRegisterValidateAndGuards()
    {
        EventPayloadRuntimeValidator.Register<ValidatedEvt>(e =>
        {
            EventPayloadRuntimeValidator.RequirePositive(e.Version, nameof(ValidatedEvt), nameof(e.Version));
            EventPayloadRuntimeValidator.RequireNonEmpty(e.Name, nameof(ValidatedEvt), nameof(e.Name));
            EventPayloadRuntimeValidator.RequireRange(e.ChunkIndex, e.ChunkTotal, nameof(ValidatedEvt), nameof(e.ChunkIndex), nameof(e.ChunkTotal));
        });

        EventPayloadRuntimeValidator.Validate(new ValidatedEvt(Guid.NewGuid(), DateTimeOffset.UtcNow, "c1", 1, "ok", 1, 2));
        var badVer = () => EventPayloadRuntimeValidator.Validate(new ValidatedEvt(Guid.NewGuid(), DateTimeOffset.UtcNow, "c1", 0, "ok", 1, 2));
        badVer.Should().Throw<InvalidIntegrationEventMetadataException>();
        var badName = () => EventPayloadRuntimeValidator.Validate(new ValidatedEvt(Guid.NewGuid(), DateTimeOffset.UtcNow, "c1", 1, "", 1, 2));
        badName.Should().Throw<InvalidIntegrationEventMetadataException>();
        var badRange = () => EventPayloadRuntimeValidator.Validate(new ValidatedEvt(Guid.NewGuid(), DateTimeOffset.UtcNow, "c1", 1, "ok", 3, 2));
        badRange.Should().Throw<InvalidIntegrationEventMetadataException>();
    }

    [Fact]
    public void RuntimeConfigServiceExtensions_And_SecretManagement_And_KernelTestAuthMarker_CoverHelpers()
    {
        var cfg = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?> { ["Demo:Flag"] = "true" })
            .AddKernelRuntimeConfigOverrides(out var provider)
            .Build();
        provider.Should().NotBeNull();

        var services = new ServiceCollection();
        services.AddLogging();
        services.AddSingleton(Substitute.For<IRuntimeConfigOverrideStore>());
        services.AddSingleton(Substitute.For<IAdminAuditWriter>());
        services.AddSingleton(Substitute.For<IRuntimeConfigInvalidationDispatcher>());
        services.AddKernelRuntimeConfigInfrastructure<DemoCatalog>(cfg, provider);
        services.AddSingleton<IMessageTransportAdapter, LocalInMemoryDatabaseTransportAdapter>();
        services.AddHealthChecks().AddKernelBrokerHealthCheck("local-broker");

        using var sp = services.BuildServiceProvider();
        sp.GetRequiredService<RuntimeConfigBaselineSnapshot>().Should().NotBeNull();
        var hc = sp.GetRequiredService<HealthCheckService>();
        hc.Should().NotBeNull();

        // KernelTestAuthMarker
        KernelTestAuthMarker.IsExplicitAdminTestToken("fake-admin-token-1").Should().BeTrue();
        KernelTestAuthMarker.IsExplicitAdminTestToken("test-admin-1").Should().BeTrue();
        KernelTestAuthMarker.IsExplicitAdminTestToken("regular").Should().BeFalse();
        KernelTestAuthMarker.IsRecognizedTestBearerHeader("Bearer fake-token-1").Should().BeTrue();
        KernelTestAuthMarker.IsRecognizedTestBearerHeader("Bearer real-jwt").Should().BeFalse();

        // EnvironmentSecretSource + KernelSecretConfigurationSource
        var envName = $"DP_TEST_SECRET_{Guid.NewGuid():N}";
        Environment.SetEnvironmentVariable(envName, "resolved-from-env");
        try
        {
            var src = new EnvironmentSecretSource();
            src.Name.Should().NotBeNullOrWhiteSpace();
            src.TryGetSecret(envName, out var resolved).Should().BeTrue();
            resolved.Should().Be("resolved-from-env");
        }
        finally
        {
            Environment.SetEnvironmentVariable(envName, null);
        }

        // KernelGraphQlOptionsValidator
        var gqlVal = new KernelGraphQlOptionsValidator();
        gqlVal.Validate(null, new KernelGraphQlOptions()).Succeeded.Should().BeTrue();
        gqlVal.Validate(null, new KernelGraphQlOptions { MaxExecutionDepth = 0, MaxOperationComplexity = 1 }).Failed.Should().BeTrue();

        // PlatformHostOptions defaults
        var hostOpts = new PlatformHostOptions();
        hostOpts.ServiceName.Should().BeEmpty();
        hostOpts.DefaultMaxRequestBodyBytes.Should().BeGreaterThan(0);

        // MessagingContracts helpers
        var ch = new LogicalChannelDescriptor(typeof(ValidatedEvt), "t.val", LogicalDeliveryMode.Broadcast, PublisherRule.SpecificService, "svc", false);
        ch.TopicName.Should().Be("t.val");
    }

    [Fact]
    public void KernelRateLimitingExtensions_ResolvePartitionKey_CoversAllSources()
    {
        var uid = Guid.NewGuid();
        var identity = Substitute.For<ICurrentIdentity>();
        identity.IsAuthenticated.Returns(true);
        identity.UserId.Returns(uid);
        Hosting.RateLimiting.KernelRateLimitingExtensions.ResolvePartitionKey(new Microsoft.AspNetCore.Http.DefaultHttpContext(), identity)
            .Should().Be($"user:{uid}");

        var claimCtx = new Microsoft.AspNetCore.Http.DefaultHttpContext
        {
            User = new System.Security.Claims.ClaimsPrincipal(
                new System.Security.Claims.ClaimsIdentity([new System.Security.Claims.Claim("sub", "abc-123")], "test"))
        };
        Hosting.RateLimiting.KernelRateLimitingExtensions.ResolvePartitionKey(claimCtx).Should().Be("user:abc-123");

        var ipCtx = new Microsoft.AspNetCore.Http.DefaultHttpContext();
        ipCtx.Connection.RemoteIpAddress = System.Net.IPAddress.Loopback;
        Hosting.RateLimiting.KernelRateLimitingExtensions.ResolvePartitionKey(ipCtx).Should().Be("ip:127.0.0.1");

        Hosting.RateLimiting.KernelRateLimitingExtensions.ResolvePartitionKey(new Microsoft.AspNetCore.Http.DefaultHttpContext())
            .Should().Be("anon:shared");
    }

    private sealed class SampleEntity(Guid id) : Entity<Guid>(id);

    public sealed record ValidatedEvt(
        Guid EventId,
        DateTimeOffset OccurredOnUtc,
        string CorrelationId,
        long? Version,
        string? Name,
        int ChunkIndex,
        int ChunkTotal) : IIntegrationEvent;

    private sealed class DemoCatalog : IRuntimeConfigCatalog
    {
        public string ServiceName => "demo";
        public IReadOnlyList<RuntimeConfigSectionDescriptor> Sections => [];
    }
}
