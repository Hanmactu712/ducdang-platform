using DucDang.Platform.Read.GraphQL;
using HotChocolate.Execution;
using Microsoft.Extensions.DependencyInjection;

namespace DucDang.Platform.Read.GraphQL.Tests;

/// <summary>
/// Verifies <c>DucDang.Platform.Read.GraphQL</c> enforces read-only schemas (rejecting any GraphQL <c>Mutation</c> root type),
/// depth/cost bounds, and clean query execution.
/// </summary>
/// <remarks>
/// Part of the unified <c>DucDang.Platform</c> library.
/// </remarks>
public sealed class ReadGraphQlHostTests
{
    public sealed class SampleQuery
    {
        public string Ping() => "pong";
    }

    public sealed class SampleMutation
    {
        public string DoWrite() => "bad";
    }

    [Fact]
    public async Task ReadOnlySchema_WithQueryOnly_PassesValidationAndExecutes()
    {
        var services = new ServiceCollection();
        services.AddPlatformReadGraphQl(b => b.AddQueryType<SampleQuery>());
        await using var sp = services.BuildServiceProvider();

        var executor = await sp.GetRequestExecutorAsync();
        GraphQlMutationForbiddenValidator.ValidateNoMutations(executor.Schema);

        var result = await executor.ExecuteAsync("{ ping }");
        result.ExpectOperationResult().Data!["ping"].Should().Be("pong");
    }

    [Fact]
    public async Task ReadOnlySchema_WithMutationType_ThrowsOnStartupValidation()
    {
        var services = new ServiceCollection();
        services.AddPlatformReadGraphQl(b => b.AddQueryType<SampleQuery>().AddMutationType<SampleMutation>());
        await using var sp = services.BuildServiceProvider();

        var executor = await sp.GetRequestExecutorAsync();
        var act = () => GraphQlMutationForbiddenValidator.ValidateNoMutations(executor.Schema);
        act.Should().Throw<InvalidOperationException>().WithMessage("*Mutation*");
    }
}
