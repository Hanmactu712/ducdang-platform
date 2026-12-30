using NetArchTest.Rules;
using DucDang.Platform.Primitives.Domain;

namespace DucDang.Platform.Unit.Tests.Architecture;

/// <summary>
/// Enforces Clean Architecture namespace-level isolation inside the single-assembly
/// <c>DucDang.Platform</c> package.
/// </summary>
public sealed class PlatformArchitectureTests
{
    private static readonly System.Reflection.Assembly PlatformAssembly = typeof(AggregateRoot<>).Assembly;

    [Fact]
    public void Primitives_MustNotDependOnSiblingCapabilitiesOrExternalFrameworks()
    {
        var result = Types.InAssembly(PlatformAssembly)
            .That()
            .ResideInNamespaceStartingWith("DucDang.Platform.Primitives")
            .ShouldNot()
            .HaveDependencyOnAny(
                "DucDang.Platform.Hosting",
                "DucDang.Platform.Read.GraphQL",
                "DucDang.Platform.Messaging",
                "DucDang.Platform.Secrets",
                "DucDang.Platform.Storage",
                "DucDang.Platform.Payments",
                "DucDang.Platform.Accounting.Vietnam",
                "Microsoft.AspNetCore",
                "Microsoft.EntityFrameworkCore",
                "Wolverine",
                "HotChocolate",
                "Amazon",
                "Google.Cloud",
                "StackExchange.Redis",
                "Serilog",
                "OpenTelemetry",
                "FastEndpoints",
                "Polly",
                "FluentValidation")
            .GetResult();

        result.IsSuccessful.Should().BeTrue(
            $"Primitives violated isolation: {string.Join(", ", result.FailingTypeNames ?? [])}");
    }

    [Fact]
    public void Hosting_MustNotDependOnGraphQlWolverineOrCloudSdks()
    {
        var result = Types.InAssembly(PlatformAssembly)
            .That()
            .ResideInNamespaceStartingWith("DucDang.Platform.Hosting")
            .ShouldNot()
            .HaveDependencyOnAny("HotChocolate", "Wolverine", "Amazon", "Google.Cloud")
            .GetResult();

        result.IsSuccessful.Should().BeTrue(
            $"Hosting violated isolation: {string.Join(", ", result.FailingTypeNames ?? [])}");
    }

    [Fact]
    public void MessagingCore_MustNotDependOnConcreteBrokerSdks()
    {
        var result = Types.InAssembly(PlatformAssembly)
            .That()
            .ResideInNamespaceStartingWith("DucDang.Platform.Messaging")
            .And()
            .DoNotResideInNamespaceStartingWith("DucDang.Platform.Messaging.Transports.RabbitMq")
            .And()
            .DoNotResideInNamespaceStartingWith("DucDang.Platform.Messaging.Aws")
            .And()
            .DoNotResideInNamespaceStartingWith("DucDang.Platform.Messaging.Gcp")
            .ShouldNot()
            .HaveDependencyOnAny("RabbitMQ.Client", "Wolverine.RabbitMQ", "Amazon", "Google.Cloud")
            .GetResult();

        result.IsSuccessful.Should().BeTrue(
            $"Messaging core violated isolation: {string.Join(", ", result.FailingTypeNames ?? [])}");
    }

    [Fact]
    public void Payments_MustNotDependOnMartenCloudBrokersOrVietnamAccounting()
    {
        var result = Types.InAssembly(PlatformAssembly)
            .That()
            .ResideInNamespaceStartingWith("DucDang.Platform.Payments")
            .ShouldNot()
            .HaveDependencyOnAny(
                "Marten",
                "Google.Cloud.PubSub",
                "Amazon",
                "DucDang.Platform.Accounting.Vietnam")
            .GetResult();

        result.IsSuccessful.Should().BeTrue(
            $"Payments violated isolation: {string.Join(", ", result.FailingTypeNames ?? [])}");
    }

    [Fact]
    public void AccountingVietnam_MustNotDependOnMartenOrPayments()
    {
        var result = Types.InAssembly(PlatformAssembly)
            .That()
            .ResideInNamespaceStartingWith("DucDang.Platform.Accounting.Vietnam")
            .ShouldNot()
            .HaveDependencyOnAny("Marten", "DucDang.Platform.Payments")
            .GetResult();

        result.IsSuccessful.Should().BeTrue(
            $"Accounting.Vietnam violated isolation: {string.Join(", ", result.FailingTypeNames ?? [])}");
    }
}
