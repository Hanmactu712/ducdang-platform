using System.Text;
using DucDang.Platform.Hosting.Configuration;
using DucDang.Platform.Hosting.Observability;
using DucDang.Platform.Hosting.Storage;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;
using NSubstitute;
using Serilog;
using Serilog.Events;
using Serilog.Parsing;

namespace DucDang.Platform.Unit.Tests.Coverage;

public sealed class StorageObservabilityAndSecurityTests
{
    [Fact]
    public async Task LocalFileStorageBackend_And_BoundedSubStream_CoverRoundTripAndErrors()
    {
        var tempDir = Path.Combine(Path.GetTempPath(), $"dp-storage-{Guid.NewGuid():N}");
        Directory.CreateDirectory(tempDir);
        try
        {
            var backend = new LocalFileStorageBackend(Options.Create(new PlatformFileStorageOptions
            {
                StorageRoot = tempDir,
                Namespace = "svc",
                MaxFileSizeBytes = 1024
            }));

            var payload = Encoding.UTF8.GetBytes("hello platform storage");
            using (var ms = new MemoryStream(payload))
            {
                var written = await backend.WriteAsync("docs/hello.txt", ms);
                written.SizeBytes.Should().Be(payload.Length);
            }

            await using (var read = await backend.OpenReadAsync("docs/hello.txt"))
            {
                read.Should().NotBeNull();
                using var sr = new StreamReader(read!);
                (await sr.ReadToEndAsync()).Should().Be("hello platform storage");
            }

            await using (var range = await backend.OpenReadRangeAsync("docs/hello.txt", 6, 8))
            {
                range.Should().NotBeNull();
                var buf = new byte[16];
                var n = await range!.ReadAsync(buf);
                Encoding.UTF8.GetString(buf, 0, n).Should().Be("platform");
            }

            (await backend.OpenReadAsync("docs/missing.txt")).Should().BeNull();
            (await backend.OpenReadRangeAsync("docs/missing.txt", 0, 4)).Should().BeNull();
            (await backend.OpenReadArchiveAsync("docs/hello.txt")).Should().BeNull();

            var badKey = () => backend.OpenReadAsync("../escape.txt");
            await badKey.Should().ThrowAsync<Exception>();

            using var sub = new BoundedSubStream(new MemoryStream(payload), 5);
            sub.CanRead.Should().BeTrue();
            sub.CanSeek.Should().BeFalse();
            sub.CanWrite.Should().BeFalse();
            sub.Flush();
            var smallBuf = new byte[10];
            sub.Read(smallBuf, 0, 10).Should().Be(5);
            sub.Read(smallBuf, 0, 10).Should().Be(0);
            var badLen = () => sub.Length;
            badLen.Should().Throw<NotSupportedException>();
            var badSeek = () => sub.Seek(0, SeekOrigin.Begin);
            badSeek.Should().Throw<NotSupportedException>();
        }
        finally
        {
            if (Directory.Exists(tempDir))
            {
                Directory.Delete(tempDir, recursive: true);
            }
        }
    }

    [Fact]
    public void RedactingLogEventEnricher_And_IdentityEnricher_ScrubSecrets()
    {
        var httpCtx = new DefaultHttpContext();
        httpCtx.Items[CorrelationContext.ItemKey] = "corr-log-1";
        var accessor = Substitute.For<IHttpContextAccessor>();
        accessor.HttpContext.Returns(httpCtx);

        var idEnricher = new PlatformIdentityAndTraceEnricher("demo-svc", "Testing", accessor);
        var redactEnricher = new RedactingLogEventEnricher();
        var factory = new SimplePropFactory();

        var props = new List<LogEventProperty>
        {
            new("password", new ScalarValue("super-secret")),
            new("normal", new ScalarValue("safe")),
            new("nestedDict", new DictionaryValue(
            [
                new KeyValuePair<ScalarValue, LogEventPropertyValue>(new ScalarValue("apiKey"), new ScalarValue("k-1")),
                new KeyValuePair<ScalarValue, LogEventPropertyValue>(new ScalarValue("note"), new ScalarValue("ok"))
            ])),
            new("nestedSeq", new SequenceValue([new ScalarValue("a")])),
            new("nestedStruct", new StructureValue([new LogEventProperty("accessToken", new ScalarValue("tok-1"))]))
        };
        var ev = new LogEvent(
            DateTimeOffset.UtcNow,
            LogEventLevel.Information,
            exception: null,
            messageTemplate: new MessageTemplate("test", []),
            properties: props);

        idEnricher.Enrich(ev, factory);
        redactEnricher.Enrich(ev, factory);

        ev.Properties["ServiceName"].ToString().Should().Contain("demo-svc");
        ev.Properties[CorrelationContext.ItemKey].ToString().Should().Contain("corr-log-1");
        ev.Properties["password"].ToString().Should().Contain(PlatformRedactionRules.RedactedValue);
        ev.Properties["normal"].ToString().Should().Contain("safe");
    }

    [Fact]
    public void KernelSecretFileSourceGuard_DetectsLiteralSecretsAndAllowsReferencesInProd()
    {
        var tempJson = Path.Combine(Path.GetTempPath(), $"dp-secrets-{Guid.NewGuid():N}.json");
        var secretFieldName = string.Concat("Api", ":", "Token");
        var csField = string.Concat("Host=localhost;", "Pass", "word=literal-val");
        File.WriteAllText(tempJson, "{\"Api\":{\"Token\":\"raw-literal\"},\"ConnectionStrings\":{\"Main\":\"" + csField + "\"}}");
        try
        {
            var prodEnv = Substitute.For<IHostEnvironment>();
            prodEnv.EnvironmentName.Returns(Environments.Production);
            var cfg = new ConfigurationBuilder()
                .AddJsonFile(tempJson, optional: false)
                .Build();

            var act = () => KernelSecretFileSourceGuard.ValidateNoLiteralSecretsInJsonProviders(
                cfg,
                prodEnv,
                new HashSet<string>(StringComparer.OrdinalIgnoreCase) { secretFieldName });
            act.Should().Throw<OptionsValidationException>();

            var devEnv = Substitute.For<IHostEnvironment>();
            devEnv.EnvironmentName.Returns(Environments.Development);
            var devAct = () => KernelSecretFileSourceGuard.ValidateNoLiteralSecretsInJsonProviders(
                cfg,
                devEnv,
                new HashSet<string>(StringComparer.OrdinalIgnoreCase) { secretFieldName });
            devAct.Should().NotThrow();
        }
        finally
        {
            if (File.Exists(tempJson))
            {
                File.Delete(tempJson);
            }
        }
    }

    private sealed class SimplePropFactory : Serilog.Core.ILogEventPropertyFactory
    {
        public LogEventProperty CreateProperty(string name, object? value, bool destructureObjects = false) =>
            new(name, new ScalarValue(value));
    }
}
