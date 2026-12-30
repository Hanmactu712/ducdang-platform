using System.Text.Json;
using DucDang.Platform.Hosting.Hosting;
using DucDang.Platform.Primitives.Application.Admin;
using DucDang.Platform.Primitives.Application.Security;
using DucDang.Platform.Read.GraphQL;
using HotChocolate.Execution;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using NSubstitute;

namespace DucDang.Platform.Unit.Tests.Coverage;

public sealed class GraphQlCoverageTests
{
    [Fact]
    public void UsePlatformReadGraphQl_RegistersConsumerAndAdminSchemas()
    {
        var profile = new PlatformHostProfile
        {
            ServiceName = "read-test",
            EnableGraphQl = true,
            EnableAdminGraphQl = true
        };
        profile.UsePlatformReadGraphQl(
            b => b.AddQueryType<SampleQuery>(),
            b => b.AddQueryType<SampleAdminQuery>());

        profile.ConfigureGraphQlServices.Should().NotBeNull();
        profile.MapGraphQlEndpoints.Should().NotBeNull();

        var services = new ServiceCollection();
        services.AddLogging();
        services.AddAuthorization();
        var config = new ConfigurationBuilder().Build();
        var env = Substitute.For<IHostEnvironment>();
        env.EnvironmentName.Returns("Testing");

        profile.ConfigureGraphQlServices!(services, config, env, profile);
        using var sp = services.BuildServiceProvider();
        sp.GetRequiredService<IKernelWebSocketRegistry>().Should().NotBeNull();
    }

    [Fact]
    public void AdminGraphQlTypes_ConstructAndExposeExpectedProperties()
    {
        var info = new AdminServiceInfoDto("svc", "1.0.0");
        info.ServiceName.Should().Be("svc");
        info.SchemaVersion.Should().Be("1.0.0");

        var now = DateTimeOffset.UtcNow;
        var from = now.AddHours(-3);
        AdminDashboardWindowHelper.ResolveGranularity(from, now).Should().Be(TrendGranularity.Hourly);
        AdminDashboardWindowHelper.ResolveGranularity(now.AddDays(-10), now).Should().Be(TrendGranularity.Daily);
        AdminDashboardWindowHelper.ValidateWindow(from, now);
        var badRange = () => AdminDashboardWindowHelper.ValidateWindow(now, from);
        badRange.Should().Throw<HotChocolate.GraphQLException>();
        var tooWide = () => AdminDashboardWindowHelper.ValidateWindow(now.AddDays(-100), now);
        tooWide.Should().Throw<HotChocolate.GraphQLException>();
        var buckets = AdminDashboardWindowHelper.BuildUtcBuckets(from, now, TrendGranularity.Hourly, [(now.AddHours(-1), 5m)]);
        buckets.Sum(b => b.Value).Should().Be(5m);
        var series = new CurrencyTrendSeriesDto("VND", buckets);
        series.Currency.Should().Be("VND");

        var fieldDto = new ServiceConfigFieldDto(
            "PermitLimit", "Permit Limit", "Max", "Integer",
            JsonSerializer.SerializeToElement(100),
            JsonSerializer.SerializeToElement(200),
            true, 10, 1000, null, false, false);
        var sectionDto = new ServiceConfigSectionDto(
            "svc", "Rate", "rate", "Rate Limiting", "Limits", 2, true, now, [fieldDto]);
        sectionDto.SectionKey.Should().Be("Rate");
        sectionDto.Fields.Should().HaveCount(1);
    }

    public sealed class SampleQuery
    {
        public string Ping() => "pong";
    }

    public sealed class SampleAdminQuery
    {
        public AdminServiceInfoDto ServiceInfo() => new("admin-test", KernelGraphQlExtensions.AdminSchemaVersion);
    }
}
