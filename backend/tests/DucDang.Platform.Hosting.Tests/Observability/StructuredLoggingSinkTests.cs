using Microsoft.Extensions.Configuration;
using DucDang.Platform.Hosting.Observability;
using Serilog;
using Serilog.Core;
using Serilog.Events;

namespace DucDang.Platform.Hosting.Tests.Observability;

/// <summary>
/// Verifies selectable Serilog structured log sinks (<c>ReadableConsole</c>, <c>CompactJson</c>, <c>RollingFile</c>)
/// and complete secret/PII redaction.
/// </summary>
/// <remarks>
/// Part of the unified <c>DucDang.Platform</c> library.
/// </remarks>
public sealed class StructuredLoggingSinkTests
{
    private sealed class CapturingSink : ILogEventSink
    {
        public List<LogEvent> Events { get; } = [];
        public void Emit(LogEvent logEvent) => Events.Add(logEvent);
    }

    [Theory]
    [InlineData(LogSinkFormat.ReadableConsole)]
    [InlineData(LogSinkFormat.CompactJson)]
    [InlineData(LogSinkFormat.RollingFile)]
    public void LoggerConfiguration_SupportsAllSinkFormats_AndRedactsSecrets(LogSinkFormat format)
    {
        var tempFile = Path.Combine(Path.GetTempPath(), $"platform-log-{Guid.NewGuid():N}.jsonl");
        try
        {
            var opts = new PlatformLoggingOptions
            {
                SinkFormat = format,
                RollingFilePath = tempFile
            };
            var capture = new CapturingSink();
            var lc = new LoggerConfiguration()
                .WriteTo.Sink(capture);

            ObservabilityExtensions.ConfigurePlatformLogger(
                lc,
                "obs-test",
                "Testing",
                new ConfigurationBuilder().Build(),
                opts,
                httpContextAccessor: null);

            using var logger = lc.CreateLogger();
            using (CorrelationContext.BeginScope("corr-123"))
            {
                logger.Information(
                    "Auth failed for {Email} with {@Creds}",
                    "alice@example.com",
                    new { ApiKey = "sk-live-secret1234567890", Password = "pw!", PromptTokens = 42 });
            }

            capture.Events.Should().ContainSingle();
            var evt = capture.Events[0];
            evt.Properties["ServiceName"].ToString().Should().Contain("obs-test");
            evt.Properties["CorrelationId"].ToString().Should().Contain("corr-123");
            evt.Properties["Email"].ToString().Should().Contain("[REDACTED]");
            var creds = evt.Properties["Creds"].ToString();
            creds.Should().NotContain("sk-live-secret1234567890");
            creds.Should().NotContain("pw!");
            creds.Should().Contain("42"); // PromptTokens preserved
        }
        finally
        {
            if (File.Exists(tempFile))
            {
                File.Delete(tempFile);
            }
        }
    }
}
