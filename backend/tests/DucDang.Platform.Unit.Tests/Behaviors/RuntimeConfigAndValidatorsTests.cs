using System.Text.Json;
using DucDang.Platform.Hosting.Configuration;
using DucDang.Platform.Primitives.Application.Admin;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;

namespace DucDang.Platform.Unit.Tests.Coverage;

public sealed class RuntimeConfigAndValidatorsTests
{
    [Fact]
    public void RuntimeConfigValidators_CoversAllValidationRules()
    {
        RuntimeConfigValidators.ValidateNonEmptyString("", "k").IsValid.Should().BeFalse();
        RuntimeConfigValidators.ValidateNonEmptyString("ok", "k").IsValid.Should().BeTrue();

        RuntimeConfigValidators.ValidateAllowedOrigin("", true).IsValid.Should().BeFalse();
        RuntimeConfigValidators.ValidateAllowedOrigin("https://example.com/", true).IsValid.Should().BeFalse();
        RuntimeConfigValidators.ValidateAllowedOrigin("not-a-uri", true).IsValid.Should().BeFalse();
        RuntimeConfigValidators.ValidateAllowedOrigin("https://example.com/path", true).IsValid.Should().BeFalse();
        RuntimeConfigValidators.ValidateAllowedOrigin("https://example.com?a=1", true).IsValid.Should().BeFalse();
        RuntimeConfigValidators.ValidateAllowedOrigin("http://localhost:3000", false).IsValid.Should().BeTrue();
        RuntimeConfigValidators.ValidateAllowedOrigin("http://localhost:3000", true).IsValid.Should().BeFalse();
        RuntimeConfigValidators.ValidateAllowedOrigin("https://app.example.com", true).IsValid.Should().BeTrue();
        RuntimeConfigValidators.ValidateAllowedOrigin("http://app.example.com", false).IsValid.Should().BeFalse();
        RuntimeConfigValidators.ValidateAllowedOrigin("ftp://app.example.com", false).IsValid.Should().BeFalse();
        RuntimeConfigValidators.ValidateAllowedOrigin("https://user:pass@app.example.com", true).IsValid.Should().BeFalse();
        RuntimeConfigValidators.ValidateAllowedOrigin("https://127.0.0.1:8080", false).IsValid.Should().BeTrue();
        RuntimeConfigValidators.ValidateAllowedOrigin("https://127.0.0.1:8080", true).IsValid.Should().BeFalse();
        RuntimeConfigValidators.ValidateAllowedOrigin("https://[::ffff:127.0.0.1]", false).IsValid.Should().BeFalse();
        RuntimeConfigValidators.ValidateAllowedOrigin("https://169.254.169.254", false).IsValid.Should().BeFalse();
        RuntimeConfigValidators.ValidateAllowedOrigin("https://internal.local", true).IsValid.Should().BeFalse();
        RuntimeConfigValidators.ValidateAllowedOrigin("https://singlelabel", true).IsValid.Should().BeFalse();

        RuntimeConfigValidators.ValidateHttpsPublicUrl("https://api.example.com/v1", false).IsValid.Should().BeTrue();
        RuntimeConfigValidators.ValidateHttpsPublicUrl("http://127.0.0.1:5000", true).IsValid.Should().BeTrue();
        RuntimeConfigValidators.ValidateHttpsPublicUrl("http://10.0.0.1", true).IsValid.Should().BeFalse();

        RuntimeConfigValidators.ValidatePublicDnsHostname("").IsValid.Should().BeFalse();
        RuntimeConfigValidators.ValidatePublicDnsHostname("https://example.com").IsValid.Should().BeFalse();
        RuntimeConfigValidators.ValidatePublicDnsHostname("example.com:443").IsValid.Should().BeFalse();
        RuntimeConfigValidators.ValidatePublicDnsHostname("1.2.3.4").IsValid.Should().BeFalse();
        RuntimeConfigValidators.ValidatePublicDnsHostname("localhost").IsValid.Should().BeFalse();
        RuntimeConfigValidators.ValidatePublicDnsHostname("svc.internal").IsValid.Should().BeFalse();
        RuntimeConfigValidators.ValidatePublicDnsHostname("bad..example.com").IsValid.Should().BeFalse();
        RuntimeConfigValidators.ValidatePublicDnsHostname("api.example.com").IsValid.Should().BeTrue();
    }

    [Fact]
    public async Task RuntimeConfigOverrideProvider_ReloadsFlattensTombstonesAndHydrates()
    {
        var baselineConfig = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Rate:Origins:0"] = "https://one.example.com",
                ["Rate:Origins:1"] = "https://two.example.com",
                ["Rate:Origins:2"] = "https://three.example.com"
            })
            .Build();
        var provider = new RuntimeConfigOverrideProvider();
        provider.Load();
        _ = RuntimeConfigBaselineSnapshot.Capture(baselineConfig, new SampleCatalog(), provider);

        var overrides = new[]
        {
            new ServiceConfigOverride
            {
                Id = Guid.NewGuid(),
                SectionKey = "Rate",
                FieldKey = "Origins",
                SerializedValue = JsonSerializer.Serialize(new[] { "https://a.example.com" }),
                UpdatedAtUtc = DateTimeOffset.UtcNow,
                UpdatedByAdminId = Guid.NewGuid()
            },
            new ServiceConfigOverride
            {
                Id = Guid.NewGuid(),
                SectionKey = "App",
                FieldKey = "Nested",
                SerializedValue = JsonSerializer.Serialize(new { boolT = true, boolF = false, num = 42, nil = (string?)null, str = "hi" }),
                UpdatedAtUtc = DateTimeOffset.UtcNow,
                UpdatedByAdminId = Guid.NewGuid()
            },
            new ServiceConfigOverride
            {
                Id = Guid.NewGuid(),
                SectionKey = "App",
                FieldKey = "Plain",
                SerializedValue = "not-json-plain",
                UpdatedAtUtc = DateTimeOffset.UtcNow,
                UpdatedByAdminId = Guid.NewGuid()
            },
            new ServiceConfigOverride
            {
                Id = Guid.NewGuid(),
                SectionKey = "App",
                FieldKey = "Empty",
                SerializedValue = " ",
                UpdatedAtUtc = DateTimeOffset.UtcNow,
                UpdatedByAdminId = Guid.NewGuid()
            },
            new ServiceConfigOverride
            {
                Id = Guid.NewGuid(),
                SectionKey = "ConnectionStrings",
                FieldKey = "DefaultConnection",
                SerializedValue = JsonSerializer.Serialize("blocked"),
                UpdatedAtUtc = DateTimeOffset.UtcNow,
                UpdatedByAdminId = Guid.NewGuid()
            },
            new ServiceConfigOverride
            {
                Id = Guid.NewGuid(),
                SectionKey = "Payments",
                FieldKey = "ApiKey",
                SerializedValue = JsonSerializer.Serialize("blocked"),
                UpdatedAtUtc = DateTimeOffset.UtcNow,
                UpdatedByAdminId = Guid.NewGuid()
            }
        };

        provider.ReloadFromOverrides(overrides);
        provider.TryGet("Rate:Origins:0", out var o0).Should().BeTrue();
        o0.Should().Be("https://a.example.com");
        provider.TryGet("Rate:Origins:2", out var o2).Should().BeTrue();
        o2.Should().BeNull();
        provider.TryGet("App:Nested:boolT", out var bt).Should().BeTrue();
        bt.Should().Be("true");
        provider.TryGet("App:Plain", out var plain).Should().BeTrue();
        plain.Should().Be("not-json-plain");
        provider.TryGet("ConnectionStrings:DefaultConnection", out _).Should().BeFalse();
        provider.TryGet("Payments:ApiKey", out _).Should().BeFalse();

        var store = new InMemoryOverrideStore();
        var services = new ServiceCollection()
            .AddSingleton<IRuntimeConfigOverrideStore>(store)
            .AddSingleton<IRuntimeConfigCatalog>(new SampleCatalog())
            .BuildServiceProvider();

        await provider.OnBrokerReconnectAsync(services);

        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Rate:Enabled"] = "true",
                ["Rate:Origins:0"] = "https://one.example.com",
                ["Rate:Origins:1"] = "https://two.example.com"
            })
            .Add(new RuntimeConfigOverrideSource(provider))
            .Build();

        var hydrator = new RuntimeConfigStartupHydrator(
            services,
            provider,
            config,
            NullLogger<RuntimeConfigStartupHydrator>.Instance);
        await hydrator.StartAsync(CancellationToken.None);
        await hydrator.StopAsync(CancellationToken.None);

        var skipConfig = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?> { ["SKIP_RUNTIME_CONFIG_HYDRATION"] = "true" })
            .Build();
        var skippedHydrator = new RuntimeConfigStartupHydrator(
            services,
            provider,
            skipConfig,
            NullLogger<RuntimeConfigStartupHydrator>.Instance);
        await skippedHydrator.StartAsync(CancellationToken.None);
    }

    [Fact]
    public async Task RuntimeConfigMutationService_CoversGetUpdateResetAndErrorPaths()
    {
        var catalog = new SampleCatalog();
        var store = new InMemoryOverrideStore();
        var provider = new RuntimeConfigOverrideProvider();
        provider.Load();
        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Rate:Enabled"] = "true",
                ["Rate:PermitLimit"] = "100",
                ["Rate:Ratio"] = "1.5",
                ["Rate:Mode"] = "Strict",
                ["Rate:Name"] = "default",
                ["Rate:Origins:0"] = "https://one.example.com"
            })
            .Build();
        var baseline = RuntimeConfigBaselineSnapshot.Capture(config, catalog, provider);
        baseline.GetBaselineRawValue("Rate", "Name").Should().Be("default");

        var audit = NSubstitute.Substitute.For<IAdminAuditWriter>();
        var dispatcher = NSubstitute.Substitute.For<IRuntimeConfigInvalidationDispatcher>();
        var svc = new RuntimeConfigMutationService(
            catalog,
            store,
            provider,
            baseline,
            audit,
            dispatcher,
            TimeProvider.System,
            NullLogger<RuntimeConfigMutationService>.Instance);

        var sections = await svc.GetSectionsAsync(config);
        sections.Should().HaveCount(1);

        static JsonElement J<T>(T val) => JsonSerializer.SerializeToElement(val);

        var adminId = Guid.NewGuid();
        (await svc.UpdateSectionAsync("Rate", 0, new Dictionary<string, JsonElement>(), "", adminId, "c1")).IsSuccess.Should().BeFalse();
        (await svc.UpdateSectionAsync("Rate", 0, new Dictionary<string, JsonElement>(), "reason", adminId, "c1")).IsSuccess.Should().BeFalse();

        (await svc.UpdateSectionAsync("Rate", 0, new Dictionary<string, JsonElement> { ["ClientSecret"] = J("x") }, "probe", adminId, "c1"))
            .Error.Should().Be(RuntimeConfigErrorCodes.SecretKeyOverrideForbidden);
        (await svc.UpdateSectionAsync("Unknown", 0, new Dictionary<string, JsonElement> { ["Foo"] = J("x") }, "probe", adminId, "c1"))
            .Error.Should().Be(RuntimeConfigErrorCodes.FieldNotManaged);
        (await svc.UpdateSectionAsync("Rate", 0, new Dictionary<string, JsonElement> { ["Missing"] = J("x") }, "probe", adminId, "c1"))
            .Error.Should().Be(RuntimeConfigErrorCodes.FieldNotManaged);
        (await svc.UpdateSectionAsync("Rate", 0, new Dictionary<string, JsonElement> { ["Locked"] = J("x") }, "probe", adminId, "c1"))
            .Error.Should().Be(RuntimeConfigErrorCodes.ValidationFailed);

        var ok = await svc.UpdateSectionAsync(
            "Rate",
            0,
            new Dictionary<string, JsonElement>
            {
                ["Enabled"] = J(false),
                ["PermitLimit"] = J(250),
                ["Ratio"] = J(2.25m),
                ["Mode"] = J("relaxed"),
                ["Name"] = J("updated"),
                ["Origins"] = J(new[] { "https://two.example.com" })
            },
            "tune limits",
            adminId,
            "corr-1",
            config);
        ok.IsSuccess.Should().BeTrue();
        ok.Value!.Version.Should().Be(1);

        (await svc.UpdateSectionAsync("Rate", 1, new Dictionary<string, JsonElement> { ["Enabled"] = J(123) }, "bad", adminId, "c2")).IsSuccess.Should().BeFalse();
        (await svc.UpdateSectionAsync("Rate", 1, new Dictionary<string, JsonElement> { ["PermitLimit"] = J(1) }, "bad", adminId, "c2")).IsSuccess.Should().BeFalse();
        (await svc.UpdateSectionAsync("Rate", 1, new Dictionary<string, JsonElement> { ["PermitLimit"] = J(99999) }, "bad", adminId, "c2")).IsSuccess.Should().BeFalse();
        (await svc.UpdateSectionAsync("Rate", 1, new Dictionary<string, JsonElement> { ["Ratio"] = J(0.0m) }, "bad", adminId, "c2")).IsSuccess.Should().BeFalse();
        (await svc.UpdateSectionAsync("Rate", 1, new Dictionary<string, JsonElement> { ["Mode"] = J("nope") }, "bad", adminId, "c2")).IsSuccess.Should().BeFalse();
        (await svc.UpdateSectionAsync("Rate", 1, new Dictionary<string, JsonElement> { ["Name"] = J("") }, "bad", adminId, "c2")).IsSuccess.Should().BeFalse();
        (await svc.UpdateSectionAsync("Rate", 1, new Dictionary<string, JsonElement> { ["Origins"] = J(Array.Empty<string>()) }, "bad", adminId, "c2")).IsSuccess.Should().BeFalse();

        (await svc.UpdateSectionAsync("Rate", 99, new Dictionary<string, JsonElement> { ["Enabled"] = J(true) }, "stale", adminId, "c3"))
            .Error.Should().Be(RuntimeConfigErrorCodes.ConcurrencyConflict);

        (await svc.ResetSectionAsync("Rate", "Name", 1, "reset name", adminId, "c4", config)).IsSuccess.Should().BeTrue();
        (await svc.ResetSectionAsync("Rate", "Locked", 2, "reset ro", adminId, "c5", config)).IsSuccess.Should().BeFalse();
        (await svc.ResetSectionAsync("Rate", null, 2, "reset all", adminId, "c6", config)).IsSuccess.Should().BeTrue();
        (await svc.ResetSectionAsync("Rate", null, 3, " ", adminId, "c7", config)).IsSuccess.Should().BeFalse();
        (await svc.ResetSectionAsync("Unknown", null, 0, "ok", adminId, "c8", config)).IsSuccess.Should().BeFalse();
    }

    private sealed class SampleCatalog : IRuntimeConfigCatalog
    {
        public string ServiceName => "sample";
        public IReadOnlyList<RuntimeConfigSectionDescriptor> Sections { get; } =
        [
            new RuntimeConfigSectionDescriptor(
                "sample",
                "Rate",
                "Rate Limiting",
                "Rate limiting section",
                [
                    new RuntimeConfigFieldDescriptor("Enabled", "Enabled", "Enable limiter", RuntimeConfigDataType.Boolean),
                    new RuntimeConfigFieldDescriptor("PermitLimit", "Permit Limit", "Max permits", RuntimeConfigDataType.Integer, MinValue: 10, MaxValue: 10000),
                    new RuntimeConfigFieldDescriptor("Ratio", "Ratio", "Ratio", RuntimeConfigDataType.Decimal, MinValue: 0.5m, MaxValue: 10m),
                    new RuntimeConfigFieldDescriptor("Mode", "Mode", "Mode", RuntimeConfigDataType.Enum, AllowedValues: ["Strict", "Relaxed"]),
                    new RuntimeConfigFieldDescriptor("Name", "Name", "Name", RuntimeConfigDataType.String, ValidatorKind: RuntimeConfigValidatorKind.NonEmptyString),
                    new RuntimeConfigFieldDescriptor("Origins", "Origins", "Origins", RuntimeConfigDataType.StringArray, ValidatorKind: RuntimeConfigValidatorKind.AllowedOrigin),
                    new RuntimeConfigFieldDescriptor("Locked", "Locked", "Locked", RuntimeConfigDataType.String, IsReadOnly: true)
                ],
                RouteSlug: "rate")
        ];
    }

    private sealed class InMemoryOverrideStore : IRuntimeConfigOverrideStore
    {
        private readonly Dictionary<(string, string), ServiceConfigOverride> _rows = new();
        private readonly Dictionary<string, ServiceConfigSectionState> _states = new(StringComparer.OrdinalIgnoreCase);

        public Task<IReadOnlyList<ServiceConfigOverride>> LoadAllAsync(CancellationToken ct = default) =>
            Task.FromResult<IReadOnlyList<ServiceConfigOverride>>(_rows.Values.ToList());

        public Task<ServiceConfigSectionState?> GetSectionStateAsync(string sectionKey, CancellationToken ct = default) =>
            Task.FromResult(_states.GetValueOrDefault(sectionKey));

        public Task<ServiceConfigSectionState> UpsertAsync(
            string sectionKey,
            long expectedVersion,
            IReadOnlyDictionary<string, string> serializedValues,
            Guid actorAdminId,
            DateTimeOffset updatedAtUtc,
            CancellationToken ct = default) =>
            UpsertAsync(sectionKey, expectedVersion, serializedValues, actorAdminId, updatedAtUtc, metadata: null, ct);

        public Task<ServiceConfigSectionState> UpsertAsync(
            string sectionKey,
            long expectedVersion,
            IReadOnlyDictionary<string, string> serializedValues,
            Guid actorAdminId,
            DateTimeOffset updatedAtUtc,
            RuntimeConfigMutationMetadata? metadata,
            CancellationToken ct = default)
        {
            var current = _states.GetValueOrDefault(sectionKey)?.Version ?? 0;
            if (current != expectedVersion)
            {
                throw new RuntimeConfigConcurrencyException(sectionKey, expectedVersion, current);
            }

            foreach (var (k, v) in serializedValues)
            {
                _rows[(sectionKey, k)] = new ServiceConfigOverride
                {
                    Id = Guid.NewGuid(),
                    SectionKey = sectionKey,
                    FieldKey = k,
                    SerializedValue = v,
                    UpdatedAtUtc = updatedAtUtc,
                    UpdatedByAdminId = actorAdminId
                };
            }

            var next = new ServiceConfigSectionState { SectionKey = sectionKey, Version = current + 1, UpdatedAtUtc = updatedAtUtc, UpdatedByAdminId = actorAdminId };
            _states[sectionKey] = next;
            return Task.FromResult(next);
        }

        public Task<ServiceConfigSectionState> ResetFieldAsync(
            string sectionKey,
            string fieldKey,
            long expectedVersion,
            Guid actorAdminId,
            DateTimeOffset updatedAtUtc,
            CancellationToken ct = default) =>
            ResetFieldAsync(sectionKey, fieldKey, expectedVersion, actorAdminId, updatedAtUtc, metadata: null, ct);

        public Task<ServiceConfigSectionState> ResetFieldAsync(
            string sectionKey,
            string fieldKey,
            long expectedVersion,
            Guid actorAdminId,
            DateTimeOffset updatedAtUtc,
            RuntimeConfigMutationMetadata? metadata,
            CancellationToken ct = default)
        {
            var current = _states.GetValueOrDefault(sectionKey)?.Version ?? 0;
            if (current != expectedVersion)
            {
                throw new RuntimeConfigConcurrencyException(sectionKey, expectedVersion, current);
            }

            _rows.Remove((sectionKey, fieldKey));
            var next = new ServiceConfigSectionState { SectionKey = sectionKey, Version = current + 1, UpdatedAtUtc = updatedAtUtc, UpdatedByAdminId = actorAdminId };
            _states[sectionKey] = next;
            return Task.FromResult(next);
        }

        public Task<ServiceConfigSectionState> ResetSectionAsync(
            string sectionKey,
            long expectedVersion,
            Guid actorAdminId,
            DateTimeOffset updatedAtUtc,
            CancellationToken ct = default) =>
            ResetSectionAsync(sectionKey, expectedVersion, actorAdminId, updatedAtUtc, excludedFieldKeys: null, metadata: null, ct);

        public Task<ServiceConfigSectionState> ResetSectionAsync(
            string sectionKey,
            long expectedVersion,
            Guid actorAdminId,
            DateTimeOffset updatedAtUtc,
            IReadOnlySet<string>? excludedFieldKeys = null,
            RuntimeConfigMutationMetadata? metadata = null,
            CancellationToken ct = default)
        {
            var current = _states.GetValueOrDefault(sectionKey)?.Version ?? 0;
            if (current != expectedVersion)
            {
                throw new RuntimeConfigConcurrencyException(sectionKey, expectedVersion, current);
            }

            foreach (var k in _rows.Keys.Where(k => k.Item1 == sectionKey && (excludedFieldKeys is null || !excludedFieldKeys.Contains(k.Item2))).ToList())
            {
                _rows.Remove(k);
            }

            var next = new ServiceConfigSectionState { SectionKey = sectionKey, Version = current + 1, UpdatedAtUtc = updatedAtUtc, UpdatedByAdminId = actorAdminId };
            _states[sectionKey] = next;
            return Task.FromResult(next);
        }
    }
}
