using DucDang.Platform.Hosting.Authentication;
using DucDang.Platform.Hosting.Configuration;
using DucDang.Platform.Hosting.Endpoints;
using DucDang.Platform.Hosting.Exports;
using DucDang.Platform.Hosting.Hosting;
using DucDang.Platform.Hosting.Security;
using DucDang.Platform.Primitives.Application.Admin;
using DucDang.Platform.Primitives.Application.Security;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;
using NSubstitute;

namespace DucDang.Platform.Unit.Tests.Coverage;

public sealed class HostingSecurityAndAdminTests
{
    [Fact]
    public void HmacEmailLookupHashGenerator_HashesRotatesAndRejectsMissingProdKey()
    {
        var opts = new EmailLookupKeyRingOptions
        {
            ActiveKeyVersion = "v2",
            Keys = new Dictionary<string, string>
            {
                ["v1"] = "old-key-value-for-rotation-test",
                ["v2"] = "new-key-value-for-rotation-test"
            }
        };
        var monitor = Substitute.For<IOptionsMonitor<EmailLookupKeyRingOptions>>();
        monitor.CurrentValue.Returns(opts);
        var env = Substitute.For<IHostEnvironment>();
        env.EnvironmentName.Returns(Environments.Development);

        var gen = new HmacEmailLookupHashGenerator(monitor, env);
        gen.CurrentKeyVersion.Should().Be("v2");
        gen.ComputeCurrentHash(null).Should().BeNull();
        gen.ComputeCurrentHash("  ").Should().BeNull();

        var h1 = gen.ComputeCurrentHash("Alice@Example.com");
        var h2 = gen.ComputeCurrentHash("alice@example.com");
        h1.Should().Be(h2).And.StartWith("v2:");

        var candidates = gen.ComputeAllCandidateHashes("alice@example.com");
        candidates.Should().HaveCount(2);
        candidates.Should().Contain(c => c.StartsWith("v1:"));
        candidates.Should().Contain(c => c.StartsWith("v2:"));

        gen.NeedsRehash(null).Should().BeTrue();
        gen.NeedsRehash("v1:abc").Should().BeTrue();
        gen.NeedsRehash(h1).Should().BeFalse();

        // Fallback key in Dev/Test when active key missing
        monitor.CurrentValue.Returns(new EmailLookupKeyRingOptions { ActiveKeyVersion = "v9", Keys = new Dictionary<string, string>() });
        gen.ComputeCurrentHash("bob@example.com").Should().StartWith("v9:");
        gen.ComputeAllCandidateHashes("bob@example.com").Should().HaveCount(1);
        gen.ComputeAllCandidateHashes("").Should().BeEmpty();

        // Prod throws when active key missing
        env.EnvironmentName.Returns(Environments.Production);
        var act = () => gen.ComputeCurrentHash("bob@example.com");
        act.Should().Throw<InvalidOperationException>();
    }

    [Fact]
    public async Task FirebaseTokenValidator_CoversTestTokensAndFailClosedBranches()
    {
        var env = Substitute.For<IHostEnvironment>();
        env.EnvironmentName.Returns("Testing");
        var marker = new KernelTestAuthMarker();

        var validator = new FirebaseTokenValidator(environment: env, testAuthMarker: marker);
        (await validator.ValidateAsync("")).Should().BeNull();
        (await validator.ValidateAsync("expired-abc")).Should().BeNull();

        var adminClaims = await validator.ValidateAsync("fake-admin-token-admin1");
        adminClaims.Should().NotBeNull();
        adminClaims!.EmailVerified.Should().BeTrue();
        adminClaims.IsAnonymous.Should().BeFalse();

        var userClaims = await validator.ValidateAsync("fake-token-user1");
        userClaims.Should().NotBeNull();
        userClaims!.Email.Should().Be("user1@test.com");

        var anonClaims = await validator.ValidateAsync($"anon-token-{Guid.NewGuid()}");
        anonClaims.Should().NotBeNull();
        anonClaims!.IsAnonymous.Should().BeTrue();

        var testClaims = await validator.ValidateAsync("test-admin-xyz");
        testClaims.Should().NotBeNull();
        testClaims!.EmailVerified.Should().BeTrue();

        // Production rejects test tokens and unconfigured JWKS
        env.EnvironmentName.Returns(Environments.Production);
        var prodValidator = new FirebaseTokenValidator(
            new Microsoft.IdentityModel.Tokens.TokenValidationParameters(),
            environment: env);
        (await prodValidator.ValidateAsync("fake-token-user1")).Should().BeNull();
    }

    [Fact]
    public void AdminTelemetryMetrics_RecordsAllCountersAndHistograms()
    {
        AdminTelemetryMetrics.RecordConfigReload("svc", "admin_mutation");
        AdminTelemetryMetrics.RecordConfigRejection("svc", "Rate", "VALIDATION_FAILED");
        AdminTelemetryMetrics.RecordInvalidationLag("svc", 12.5);
        AdminTelemetryMetrics.RecordExportRejection("svc", "audit-logs", "EXPORT_ROW_LIMIT_EXCEEDED");
    }

    [Fact]
    public void KernelAdminEndpointExtensions_And_OpenApi_MapCleanly()
    {
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions { EnvironmentName = "Testing" });
        builder.Services.AddAuthorization();
        builder.Services.AddKernelAuthorization(builder.Configuration);
        builder.Services.AddKernelOpenApi("Test API", builder.Environment);

        using var app = builder.Build();
        app.MapKernelAdminConfigEndpoints<EmptyCatalog>("demo-service", "/api/v1/admin");
        app.MapKernelAdminObservationEndpoints("demo-service", "/api/v1/admin", includeActivityExport: true);
    }

    [Fact]
    public void AdminAuditAndExportContracts_CoverHelpers()
    {
        var entry = new AdminAuditEntry
        {
            Id = Guid.NewGuid(),
            ServiceName = "svc",
            ActorAdminId = Guid.NewGuid(),
            Action = "config.updated",
            TargetType = "ServiceConfig",
            TargetId = "Rate",
            Reason = "tune",
            RedactedDiffSummary = "Limit=>200",
            Outcome = AdminAuditOutcomes.Succeeded,
            CorrelationId = "corr-1",
            OccurredAtUtc = DateTimeOffset.UtcNow
        };
        var dto = AdminAuditEntryDto.FromEntity(entry);
        dto.ServiceName.Should().Be("svc");
        AdminObservationExportColumns.AuditLogColumns.Should().NotBeEmpty();
        AdminObservationExportColumns.AuditCsvSelector(dto).Should().NotBeEmpty();
        AdminObservationExportColumns.ActivityLogColumns.Should().NotBeEmpty();

        var activity = new AdminActivityLogDto(
            "evt-1", "svc", "login", "u1", "target-1", "User logged in", "ok", "corr-1", DateTimeOffset.UtcNow, false);
        AdminObservationExportColumns.ActivityCsvSelector(activity).Should().NotBeEmpty();
    }

    private sealed class EmptyCatalog : IRuntimeConfigCatalog
    {
        public string ServiceName => "demo-service";
        public IReadOnlyList<RuntimeConfigSectionDescriptor> Sections => [];
    }
}
