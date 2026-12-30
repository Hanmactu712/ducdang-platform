using Microsoft.Extensions.Hosting;

namespace DucDang.Platform.Hosting.Security;

/// <summary>
/// Explicit marker registered ONLY by <c>AddKernelTestAuthentication()</c> in automated test fixtures.
/// Test tokens are unreachable unless BOTH the environment is <c>IntegrationTest</c> or <c>Testing</c>
/// AND this marker is present in DI.
/// </summary>
/// <remarks>
/// Part of the unified <c>DucDang.Platform</c> library.
/// </remarks>
public sealed class KernelTestAuthMarker
{
    /// <summary>Integration Test Environment constant.</summary>
    public const string IntegrationTestEnvironment = "IntegrationTest";
    /// <summary>Testing Environment constant.</summary>
    public const string TestingEnvironment = "Testing";

    /// <summary>Returns <c>true</c> only when <paramref name="environment"/> is <c>IntegrationTest</c> or <c>Testing</c>.</summary>
    public static bool IsTestEnvironment(IHostEnvironment? environment) =>
        environment is not null
        && (environment.IsEnvironment(IntegrationTestEnvironment)
            || environment.IsEnvironment(TestingEnvironment));

    /// <summary>Returns <c>true</c> only when running in a test environment AND <paramref name="marker"/> is registered.</summary>
    public static bool IsEnabled(IHostEnvironment? environment, KernelTestAuthMarker? marker) =>
        marker is not null && IsTestEnvironment(environment);

    /// <summary>Returns <c>true</c> when <paramref name="rawToken"/> uses an explicit admin test token prefix.</summary>
    public static bool IsExplicitAdminTestToken(string? rawToken) =>
        !string.IsNullOrWhiteSpace(rawToken)
        && (rawToken.StartsWith("fake-admin-token-", StringComparison.OrdinalIgnoreCase)
            || rawToken.StartsWith("test-admin-", StringComparison.OrdinalIgnoreCase));

    /// <summary>Returns <c>true</c> when <paramref name="authorizationHeader"/> uses a recognized test bearer token prefix.</summary>
    public static bool IsRecognizedTestBearerHeader(string? authorizationHeader) =>
        !string.IsNullOrWhiteSpace(authorizationHeader)
        && (authorizationHeader.StartsWith("Bearer fake-token-", StringComparison.OrdinalIgnoreCase)
            || authorizationHeader.StartsWith("Bearer fake-admin-token-", StringComparison.OrdinalIgnoreCase)
            || authorizationHeader.StartsWith("Bearer test-", StringComparison.OrdinalIgnoreCase)
            || authorizationHeader.StartsWith("Bearer anon-token-", StringComparison.OrdinalIgnoreCase)
            || authorizationHeader.StartsWith("Bearer expired-", StringComparison.OrdinalIgnoreCase));
}
