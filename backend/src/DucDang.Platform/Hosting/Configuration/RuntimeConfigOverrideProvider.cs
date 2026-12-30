using System.Globalization;
using System.Text.Json;
using DucDang.Platform.Primitives.Application;
using DucDang.Platform.Primitives.Application.Admin;
using DucDang.Platform.Primitives.Common;
using DucDang.Platform.Primitives.Domain;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace DucDang.Platform.Hosting.Configuration;

/// <summary>
/// <see cref="IConfigurationSource"/> exposing the singleton <see cref="RuntimeConfigOverrideProvider"/>.
/// </summary>
public sealed class RuntimeConfigOverrideSource(RuntimeConfigOverrideProvider provider) : IConfigurationSource
{
    /// <summary>Build.</summary>
    /// <param name="builder">builder.</param>
    /// <returns>Operation result.</returns>
    public IConfigurationProvider Build(IConfigurationBuilder builder) => provider;
}

/// <summary>
/// Highest-precedence in-memory <see cref="ConfigurationProvider"/> backed by per-service DB overrides.
/// Starts intentionally empty during <see cref="Load"/> so host construction and contract exporter tooling
/// never access an unmigrated or unavailable database; populated post-migration and on broker reconnects.
/// </summary>
/// <remarks>
/// Part of the unified <c>DucDang.Platform</c> library.
/// </remarks>
public sealed class RuntimeConfigOverrideProvider : ConfigurationProvider
{
    private readonly Lock _sync = new();
    private readonly Dictionary<string, int> _baselineArrayCounts = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, int> _maxArrayCounts = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>Load.</summary>
    public override void Load()
    {
        lock (_sync)
        {
            Data = new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase);
        }
    }

    internal void RegisterBaselineArrayLength(string configKey, int length)
    {
        if (string.IsNullOrWhiteSpace(configKey) || length <= 0)
        {
            return;
        }

        lock (_sync)
        {
            _baselineArrayCounts[configKey] = Math.Max(
                _baselineArrayCounts.GetValueOrDefault(configKey),
                length);
        }
    }

    /// <summary>Reload From Dictionary.</summary>
    /// <param name="overrides">overrides.</param>
    public void ReloadFromDictionary(IReadOnlyDictionary<string, string?> overrides)
    {
        ArgumentNullException.ThrowIfNull(overrides);

        lock (_sync)
        {
            Data = new Dictionary<string, string?>(overrides, StringComparer.OrdinalIgnoreCase);
        }

        OnReload();
    }

    /// <summary>Reload From Overrides.</summary>
    /// <param name="overrides">overrides.</param>
    /// <param name="secretKeyProviders">secret Key Providers.</param>
    public void ReloadFromOverrides(
        IEnumerable<ServiceConfigOverride> overrides,
        IEnumerable<IServiceSecretKeyProvider>? secretKeyProviders = null)
    {
        ArgumentNullException.ThrowIfNull(overrides);

        var next = new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase);
        Dictionary<string, int> knownArrayLimits;
        lock (_sync)
        {
            knownArrayLimits = new Dictionary<string, int>(_baselineArrayCounts, StringComparer.OrdinalIgnoreCase);
            foreach (var (k, v) in _maxArrayCounts)
            {
                knownArrayLimits[k] = Math.Max(knownArrayLimits.GetValueOrDefault(k), v);
            }
        }

        var observedArrayCounts = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);

        foreach (var entry in overrides)
        {
            if (string.IsNullOrWhiteSpace(entry.SectionKey) || string.IsNullOrWhiteSpace(entry.FieldKey))
            {
                continue;
            }

            var configKey = $"{entry.SectionKey}:{entry.FieldKey}";
            if (RuntimeConfigSecretGuard.IsForbiddenSecretKey(entry.SectionKey, entry.FieldKey, secretKeyProviders))
            {
                continue;
            }

            FlattenSerializedValue(configKey, entry.SerializedValue, next, knownArrayLimits, observedArrayCounts);
        }

        lock (_sync)
        {
            foreach (var (k, v) in observedArrayCounts)
            {
                _maxArrayCounts[k] = Math.Max(_maxArrayCounts.GetValueOrDefault(k), v);
            }
        }

        ReloadFromDictionary(next);
    }

    /// <summary>On Broker Reconnect Async.</summary>
    /// <param name="services">services.</param>
    /// <param name="ct">ct.</param>
    /// <returns>Operation result.</returns>
    public async Task OnBrokerReconnectAsync(IServiceProvider services, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(services);

        await using var scope = services.CreateAsyncScope();
        _ = scope.ServiceProvider.GetService<RuntimeConfigBaselineSnapshot>();
        var store = scope.ServiceProvider.GetService<IRuntimeConfigOverrideStore>();
        if (store is null)
        {
            return;
        }

        var rows = await store.LoadAllAsync(ct).ConfigureAwait(false);
        var secretProviders = scope.ServiceProvider.GetServices<IServiceSecretKeyProvider>();
        ReloadFromOverrides(rows, secretProviders);

        var catalog = scope.ServiceProvider.GetService<IRuntimeConfigCatalog>();
        AdminTelemetryMetrics.RecordConfigReload(catalog?.ServiceName ?? "unknown", "broker_reconnect");
    }

    private static void FlattenSerializedValue(
        string configKey,
        string serializedValue,
        IDictionary<string, string?> target,
        IReadOnlyDictionary<string, int> knownArrayLimits,
        IDictionary<string, int> observedArrayCounts)
    {
        if (string.IsNullOrWhiteSpace(serializedValue))
        {
            target[configKey] = null;
            return;
        }

        try
        {
            using var doc = JsonDocument.Parse(serializedValue);
            FlattenJsonElement(configKey, doc.RootElement, target, knownArrayLimits, observedArrayCounts);
        }
        catch (JsonException)
        {
            target[configKey] = serializedValue;
        }
    }

    private static void FlattenJsonElement(
        string key,
        JsonElement element,
        IDictionary<string, string?> target,
        IReadOnlyDictionary<string, int> knownArrayLimits,
        IDictionary<string, int> observedArrayCounts)
    {
        switch (element.ValueKind)
        {
            case JsonValueKind.String:
                target[key] = element.GetString();
                break;
            case JsonValueKind.Number:
                target[key] = element.GetRawText();
                break;
            case JsonValueKind.True:
                target[key] = "true";
                break;
            case JsonValueKind.False:
                target[key] = "false";
                break;
            case JsonValueKind.Null:
                target[key] = null;
                break;
            case JsonValueKind.Array:
                var index = 0;
                foreach (var item in element.EnumerateArray())
                {
                    FlattenJsonElement($"{key}:{index++}", item, target, knownArrayLimits, observedArrayCounts);
                }

                var existingObserved = observedArrayCounts.TryGetValue(key, out var observedCount) ? observedCount : 0;
                observedArrayCounts[key] = Math.Max(existingObserved, index);
                var prevMax = knownArrayLimits.TryGetValue(key, out var limit) ? limit : 0;
                for (var stale = index; stale < prevMax; stale++)
                {
                    // Tombstone trailing indices so ConfigurationBinder does not resurrect lower-precedence baseline items.
                    target[$"{key}:{stale}"] = null;
                }
                break;
            case JsonValueKind.Object:
                foreach (var prop in element.EnumerateObject())
                {
                    FlattenJsonElement($"{key}:{prop.Name}", prop.Value, target, knownArrayLimits, observedArrayCounts);
                }
                break;
            default:
                target[key] = element.GetRawText();
                break;
        }
    }
}

internal static class RuntimeConfigSecretGuard
{
    private static readonly HashSet<string> s_forbiddenExactKeys = new(StringComparer.OrdinalIgnoreCase)
    {
        "Redis:Configuration"
    };

    private static readonly string[] s_forbiddenSubstrings =
    [
        "Secret",
        "PreviousSecretKey",
        "ApiKey",
        "WebhookSecret",
        "ChecksumKey",
        "IpnSecret",
        "PrivateKey",
        "SigningKey",
        "EncryptionKey",
        "AccessKey",
        "MasterKey",
        "ProtectionKey",
        "Password"
    ];

    public static bool IsForbiddenSecretKey(
        string sectionKey,
        string fieldKey,
        IEnumerable<IServiceSecretKeyProvider>? secretKeyProviders = null)
    {
        var fullKey = string.IsNullOrWhiteSpace(sectionKey) ? fieldKey : $"{sectionKey}:{fieldKey}";
        if (s_forbiddenExactKeys.Contains(fullKey))
        {
            return true;
        }

        if (secretKeyProviders is not null)
        {
            foreach (var provider in secretKeyProviders)
            {
                if (provider is null)
                {
                    continue;
                }

                if (provider.SecretKeys.Contains(fullKey, StringComparer.OrdinalIgnoreCase)
                    || provider.ExactForbiddenOverrideKeys.Contains(fullKey, StringComparer.OrdinalIgnoreCase))
                {
                    return true;
                }
            }
        }

        if (fullKey.StartsWith("ConnectionStrings:", StringComparison.OrdinalIgnoreCase)
            || string.Equals(sectionKey, "ConnectionStrings", StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        foreach (var pattern in s_forbiddenSubstrings)
        {
            if (fullKey.Contains(pattern, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        return false;
    }
}

/// <summary>
/// Captures baseline configuration values for cataloged runtime fields prior to override hydration
/// so reset operations and admin diff displays always expose authoritative defaults.
/// </summary>
public sealed class RuntimeConfigBaselineSnapshot
{
    private readonly Dictionary<(string SectionKey, string FieldKey), string?> _values;

    private RuntimeConfigBaselineSnapshot(Dictionary<(string SectionKey, string FieldKey), string?> values)
    {
        _values = values;
    }

    /// <summary>Capture.</summary>
    /// <param name="configuration">configuration.</param>
    /// <param name="catalog">catalog.</param>
    /// <param name="provider">provider.</param>
    /// <returns>Operation result.</returns>
    public static RuntimeConfigBaselineSnapshot Capture(
        IConfiguration configuration,
        IRuntimeConfigCatalog catalog,
        RuntimeConfigOverrideProvider? provider = null)
    {
        ArgumentNullException.ThrowIfNull(configuration);
        ArgumentNullException.ThrowIfNull(catalog);

        var values = new Dictionary<(string, string), string?>(SectionFieldComparer.Instance);
        foreach (var section in catalog.Sections)
        {
            foreach (var field in section.Fields)
            {
                if (field.DataType == RuntimeConfigDataType.StringArray)
                {
                    var arrayValues = ReadConfigurationStringArray(configuration, $"{section.SectionKey}:{field.FieldKey}");
                    provider?.RegisterBaselineArrayLength($"{section.SectionKey}:{field.FieldKey}", arrayValues.Count);
                    values[(section.SectionKey, field.FieldKey)] = arrayValues.Count > 0
                        ? JsonSerializer.Serialize(arrayValues)
                        : "[]";
                }
                else
                {
                    values[(section.SectionKey, field.FieldKey)] = configuration[$"{section.SectionKey}:{field.FieldKey}"];
                }
            }
        }

        return new RuntimeConfigBaselineSnapshot(values);
    }

    internal static IReadOnlyList<string> ReadConfigurationStringArray(IConfiguration configuration, string key)
    {
        var children = configuration.GetSection(key).GetChildren()
            .OrderBy(c => int.TryParse(c.Key, NumberStyles.Integer, CultureInfo.InvariantCulture, out var idx) ? idx : int.MaxValue)
            .ThenBy(c => c.Key, StringComparer.OrdinalIgnoreCase)
            .Select(c => c.Value)
            .Where(v => !string.IsNullOrWhiteSpace(v))
            .Select(v => v!.Trim())
            .ToArray();
        return children;
    }

    /// <summary>Get Baseline Raw Value.</summary>
    /// <param name="sectionKey">section Key.</param>
    /// <param name="fieldKey">field Key.</param>
    /// <returns>Operation result.</returns>
    public string? GetBaselineRawValue(string sectionKey, string fieldKey) =>
        _values.GetValueOrDefault((sectionKey, fieldKey));

    private sealed class SectionFieldComparer : IEqualityComparer<(string SectionKey, string FieldKey)>
    {
        public static readonly SectionFieldComparer Instance = new();

        public bool Equals((string SectionKey, string FieldKey) x, (string SectionKey, string FieldKey) y) =>
            string.Equals(x.SectionKey, y.SectionKey, StringComparison.OrdinalIgnoreCase)
            && string.Equals(x.FieldKey, y.FieldKey, StringComparison.OrdinalIgnoreCase);

        public int GetHashCode((string SectionKey, string FieldKey) obj) =>
            HashCode.Combine(
                StringComparer.OrdinalIgnoreCase.GetHashCode(obj.SectionKey),
                StringComparer.OrdinalIgnoreCase.GetHashCode(obj.FieldKey));
    }
}

/// <summary>
/// Hydrates <see cref="RuntimeConfigOverrideProvider"/> from PostgreSQL once at startup after migrations complete.
/// Automatically bypassed when <c>PLATFORM_CONTRACT_EXPORTER=true</c> or <c>SKIP_RUNTIME_CONFIG_HYDRATION=true</c>.
/// </summary>
public sealed class RuntimeConfigStartupHydrator(
    IServiceProvider services,
    RuntimeConfigOverrideProvider provider,
    IConfiguration configuration,
    ILogger<RuntimeConfigStartupHydrator> logger) : IHostedService
{
    /// <summary>Start Async.</summary>
    /// <param name="cancellationToken">cancellation Token.</param>
    /// <returns>Operation result.</returns>
    public async Task StartAsync(CancellationToken cancellationToken)
    {
        if (configuration is IConfigurationBuilder cfgBuilder)
        {
            var existingSource = cfgBuilder.Sources.OfType<RuntimeConfigOverrideSource>().FirstOrDefault();
            if (existingSource is not null && cfgBuilder.Sources[^1] != existingSource)
            {
                cfgBuilder.Sources.Remove(existingSource);
                cfgBuilder.Sources.Add(existingSource);
            }
        }

        if (string.Equals(configuration["PLATFORM_CONTRACT_EXPORTER"], "true", StringComparison.OrdinalIgnoreCase)
            || string.Equals(configuration["SKIP_RUNTIME_CONFIG_HYDRATION"], "true", StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        await using var scope = services.CreateAsyncScope();
        _ = scope.ServiceProvider.GetService<RuntimeConfigBaselineSnapshot>();
        var store = scope.ServiceProvider.GetService<IRuntimeConfigOverrideStore>();
        if (store is null)
        {
            return;
        }

        var rows = await store.LoadAllAsync(cancellationToken).ConfigureAwait(false);
        provider.ReloadFromOverrides(rows);
        logger.LogInformation("Hydrated {OverrideCount} runtime configuration overrides from persistence.", rows.Count);
    }

    /// <summary>Stop Async.</summary>
    /// <param name="cancellationToken">cancellation Token.</param>
    /// <returns>Operation result.</returns>
    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;
}

/// <summary>
/// Optional host/service runtime configuration validation context passed to Kernel mutation services.
/// </summary>
public sealed class RuntimeConfigValidationContext
{
}

/// <summary>
/// Validates, persists, audits, locally reloads, and invalidates runtime configuration updates and resets.
/// </summary>
/// <remarks>
/// Part of the unified <c>DucDang.Platform</c> library.
/// </remarks>
public sealed class RuntimeConfigMutationService(
    IRuntimeConfigCatalog catalog,
    IRuntimeConfigOverrideStore store,
    RuntimeConfigOverrideProvider provider,
    RuntimeConfigBaselineSnapshot baseline,
    IAdminAuditWriter auditWriter,
    IRuntimeConfigInvalidationDispatcher invalidationDispatcher,
    TimeProvider timeProvider,
    ILogger<RuntimeConfigMutationService> logger,
    IHostEnvironment? environment = null,
    RuntimeConfigValidationContext? validationContext = null,
    IEnumerable<IRuntimeConfigFieldValidator>? fieldValidators = null,
    IEnumerable<IServiceSecretKeyProvider>? secretKeyProviders = null,
    IEnumerable<IRuntimeConfigReadSyncMessageFactory>? readSyncMessageFactories = null,
    IEventBus? eventBus = null)
{
    private readonly IReadOnlyList<IRuntimeConfigReadSyncMessageFactory> _readSyncFactories =
        readSyncMessageFactories?.Where(static f => f is not null).ToArray() ?? [];

    /// <summary>
    /// Optional factory producing a cross-replica invalidation integration event emitted inside the atomic outbox commit.
    /// </summary>
    public Func<string, string, string?, long, DateTimeOffset, string, object>? InvalidationEventFactory { get; set; }
    /// <summary>Get Sections Async.</summary>
    /// <param name="configuration">configuration.</param>
    /// <param name="ct">ct.</param>
    /// <returns>Operation result.</returns>
    public async Task<IReadOnlyList<ServiceConfigSectionDto>> GetSectionsAsync(
        IConfiguration configuration,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(configuration);

        var overrides = await store.LoadAllAsync(ct).ConfigureAwait(false);
        var overrideMap = overrides.ToDictionary(
            o => (o.SectionKey, o.FieldKey),
            o => o,
            SectionFieldTupleComparer.Instance);

        IReadOnlyDictionary<string, ServiceConfigSectionState>? preloadedStates = store is IBatchRuntimeConfigSectionStateReader batchReader
            ? await batchReader.LoadAllSectionStatesAsync(ct).ConfigureAwait(false)
            : null;

        var list = new List<ServiceConfigSectionDto>(catalog.Sections.Count);
        foreach (var section in catalog.Sections)
        {
            ServiceConfigSectionState? state;
            if (preloadedStates is not null)
            {
                preloadedStates.TryGetValue(section.SectionKey, out state);
            }
            else
            {
                state = await store.GetSectionStateAsync(section.SectionKey, ct).ConfigureAwait(false);
            }

            list.Add(BuildSectionDto(section, state, overrideMap, configuration));
        }

        return list;
    }

    /// <summary>Update Section Async.</summary>
    /// <param name="sectionKeyOrSlug">section Key Or Slug.</param>
    /// <param name="expectedVersion">expected Version.</param>
    /// <param name="updates">updates.</param>
    /// <param name="reason">reason.</param>
    /// <param name="actorAdminId">actor Admin Id.</param>
    /// <param name="correlationId">correlation Id.</param>
    /// <param name="configuration">configuration.</param>
    /// <param name="ct">ct.</param>
    /// <returns>Operation result.</returns>
    public async Task<DucDang.Platform.Primitives.Common.Result<ServiceConfigSectionDto>> UpdateSectionAsync(
        string sectionKeyOrSlug,
        long expectedVersion,
        IReadOnlyDictionary<string, JsonElement> updates,
        string? reason,
        Guid actorAdminId,
        string correlationId,
        IConfiguration? configuration = null,
        CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(reason) || reason.Trim().Length > 500)
        {
            return Result<ServiceConfigSectionDto>.Failure(
                RuntimeConfigErrorCodes.ValidationFailed,
                "Reason must be non-empty and at most 500 characters.");
        }

        if (updates is null || updates.Count == 0)
        {
            return Result<ServiceConfigSectionDto>.Failure(
                RuntimeConfigErrorCodes.ValidationFailed,
                "At least one field update is required.");
        }

        var trimmedReason = reason.Trim();

        // Enforce fail-closed secret/credential denylist BEFORE catalog resolution -> 422 SECRET_KEY_OVERRIDE_FORBIDDEN
        foreach (var (rawKey, _) in updates)
        {
            if (RuntimeConfigSecretGuard.IsForbiddenSecretKey(sectionKeyOrSlug, rawKey, secretKeyProviders))
            {
                await RecordRejectedProbeAsync(
                    sectionKeyOrSlug,
                    rawKey,
                    trimmedReason,
                    actorAdminId,
                    correlationId,
                    RuntimeConfigErrorCodes.SecretKeyOverrideForbidden,
                    "Secret, credential, connection string, and signing keys are forbidden from DB-backed overrides.",
                    ct).ConfigureAwait(false);

                return Result<ServiceConfigSectionDto>.Failure(
                    RuntimeConfigErrorCodes.SecretKeyOverrideForbidden,
                    $"Configuration key '{sectionKeyOrSlug}:{rawKey}' is a secret/credential key and cannot be overridden via runtime configuration.");
            }
        }

        var section = catalog.FindSection(sectionKeyOrSlug);
        if (section is null)
        {
            await RecordRejectedProbeAsync(
                sectionKeyOrSlug,
                string.Join(",", updates.Keys),
                trimmedReason,
                actorAdminId,
                correlationId,
                RuntimeConfigErrorCodes.FieldNotManaged,
                "Unknown runtime configuration section.",
                ct).ConfigureAwait(false);

            return Result<ServiceConfigSectionDto>.Failure(
                RuntimeConfigErrorCodes.FieldNotManaged,
                $"Configuration section '{sectionKeyOrSlug}' is not managed.");
        }

        var serializedValues = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        var diffParts = new List<string>(updates.Count);

        foreach (var (rawKey, rawValue) in updates)
        {
            var field = section.FindField(rawKey);
            if (field is null)
            {
                await RecordRejectedProbeAsync(
                    section.SectionKey,
                    rawKey,
                    trimmedReason,
                    actorAdminId,
                    correlationId,
                    RuntimeConfigErrorCodes.FieldNotManaged,
                    "Field is excluded or not registered in runtime configuration catalog.",
                    ct).ConfigureAwait(false);

                return Result<ServiceConfigSectionDto>.Failure(
                    RuntimeConfigErrorCodes.FieldNotManaged,
                    $"Configuration field '{section.SectionKey}:{rawKey}' is excluded or not managed.");
            }

            if (field.IsReadOnly)
            {
                await RecordRejectedProbeAsync(
                    section.SectionKey,
                    field.FieldKey,
                    trimmedReason,
                    actorAdminId,
                    correlationId,
                    RuntimeConfigErrorCodes.ValidationFailed,
                    "Field is read-only and cannot be modified.",
                    ct).ConfigureAwait(false);

                return Result<ServiceConfigSectionDto>.Failure(
                    RuntimeConfigErrorCodes.ValidationFailed,
                    $"Configuration field '{section.SectionKey}:{field.FieldKey}' is read-only and cannot be modified.");
            }

            var validation = ValidateAndSerialize(section, field, rawValue, out var serialized);
            if (!validation.IsValid || serialized is null)
            {
                await RecordRejectedProbeAsync(
                    section.SectionKey,
                    field.FieldKey,
                    trimmedReason,
                    actorAdminId,
                    correlationId,
                    RuntimeConfigErrorCodes.ValidationFailed,
                    validation.ErrorMessage ?? "Validation failed.",
                    ct).ConfigureAwait(false);

                return Result<ServiceConfigSectionDto>.Failure(
                    RuntimeConfigErrorCodes.ValidationFailed,
                    validation.ErrorMessage ?? "Validation failed.");
            }

            serializedValues[field.FieldKey] = serialized;
            diffParts.Add($"{field.FieldKey}=>{serialized}");
        }

        var preMutationOverrides = await store.LoadAllAsync(ct).ConfigureAwait(false);
        var postMutationMap = preMutationOverrides.ToDictionary(
            o => (o.SectionKey, o.FieldKey),
            o => o,
            SectionFieldTupleComparer.Instance);
        var nowUtc = timeProvider.GetUtcNow();
        foreach (var (fieldKey, serialized) in serializedValues)
        {
            postMutationMap[(section.SectionKey, fieldKey)] = new ServiceConfigOverride
            {
                Id = Guid.NewGuid(),
                SectionKey = section.SectionKey,
                FieldKey = fieldKey,
                SerializedValue = serialized,
                UpdatedAtUtc = nowUtc,
                UpdatedByAdminId = actorAdminId
            };
        }

        ServiceConfigSectionState updatedState;
        var auditEntry = new AdminAuditEntry
        {
            Id = Guid.NewGuid(),
            ServiceName = catalog.ServiceName,
            ActorAdminId = actorAdminId,
            Action = "config.updated",
            TargetType = "ServiceConfig",
            TargetId = section.SectionKey,
            Reason = trimmedReason,
            RedactedDiffSummary = TruncateSummary(string.Join("; ", diffParts)),
            Outcome = AdminAuditOutcomes.Succeeded,
            CorrelationId = correlationId,
            OccurredAtUtc = nowUtc
        };
        Func<long, IReadOnlyList<object>> outboxMessagesFactory = version =>
            BuildOutboxMessages(section, version, auditEntry, postMutationMap, configuration, actorAdminId, nowUtc, correlationId);

        var mutationMetadata = new RuntimeConfigMutationMetadata(catalog.ServiceName, trimmedReason, correlationId);
        try
        {
            updatedState = store.HandlesAtomicAuditAndOutbox
                ? await store.UpsertAtomicAsync(
                    section.SectionKey,
                    expectedVersion,
                    serializedValues,
                    auditEntry,
                    outboxMessagesFactory,
                    actorAdminId,
                    nowUtc,
                    mutationMetadata,
                    ct).ConfigureAwait(false)
                : await store.UpsertAsync(
                    section.SectionKey,
                    expectedVersion,
                    serializedValues,
                    actorAdminId,
                    nowUtc,
                    mutationMetadata,
                    ct).ConfigureAwait(false);
        }
        catch (RuntimeConfigConcurrencyException ex)
        {
            return Result<ServiceConfigSectionDto>.Failure(
                RuntimeConfigErrorCodes.ConcurrencyConflict,
                new { sectionKey = ex.SectionKey, expectedVersion = ex.ExpectedVersion, actualVersion = ex.ActualVersion });
        }

        var allOverrides = await store.LoadAllAsync(ct).ConfigureAwait(false);
        provider.ReloadFromOverrides(allOverrides);
        AdminTelemetryMetrics.RecordConfigReload(catalog.ServiceName, "admin_mutation");

        var overrideMap = allOverrides.ToDictionary(
            o => (o.SectionKey, o.FieldKey),
            o => o,
            SectionFieldTupleComparer.Instance);
        var updatedDto = BuildSectionDto(section, updatedState, overrideMap, configuration);

        if (!store.HandlesAtomicAuditAndOutbox)
        {
            await auditWriter.WriteAsync(auditEntry, ct).ConfigureAwait(false);
            await TryDispatchInvalidationAsync(section.SectionKey, updatedState.Version, ct).ConfigureAwait(false);
            await TryPublishReadSyncFallbackAsync(updatedDto, auditEntry, nowUtc, correlationId, ct).ConfigureAwait(false);
        }

        return Result<ServiceConfigSectionDto>.Success(updatedDto);
    }

    /// <summary>Reset Section Async.</summary>
    /// <param name="sectionKeyOrSlug">section Key Or Slug.</param>
    /// <param name="fieldKey">field Key.</param>
    /// <param name="expectedVersion">expected Version.</param>
    /// <param name="reason">reason.</param>
    /// <param name="actorAdminId">actor Admin Id.</param>
    /// <param name="correlationId">correlation Id.</param>
    /// <param name="configuration">configuration.</param>
    /// <param name="ct">ct.</param>
    /// <returns>Operation result.</returns>
    public async Task<DucDang.Platform.Primitives.Common.Result<ServiceConfigSectionDto>> ResetSectionAsync(
        string sectionKeyOrSlug,
        string? fieldKey,
        long expectedVersion,
        string? reason,
        Guid actorAdminId,
        string correlationId,
        IConfiguration? configuration = null,
        CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(reason) || reason.Trim().Length > 500)
        {
            return Result<ServiceConfigSectionDto>.Failure(
                RuntimeConfigErrorCodes.ValidationFailed,
                "Reason must be non-empty and at most 500 characters.");
        }

        var trimmedReason = reason.Trim();
        var section = catalog.FindSection(sectionKeyOrSlug);
        if (section is null)
        {
            return Result<ServiceConfigSectionDto>.Failure(
                RuntimeConfigErrorCodes.FieldNotManaged,
                $"Configuration section '{sectionKeyOrSlug}' is not managed.");
        }

        RuntimeConfigFieldDescriptor? field = null;
        if (!string.IsNullOrWhiteSpace(fieldKey))
        {
            field = section.FindField(fieldKey);
            if (field is null)
            {
                return Result<ServiceConfigSectionDto>.Failure(
                    RuntimeConfigErrorCodes.FieldNotManaged,
                    $"Configuration field '{section.SectionKey}:{fieldKey}' is excluded or not managed.");
            }

            if (field.IsReadOnly)
            {
                await RecordRejectedProbeAsync(
                    section.SectionKey,
                    field.FieldKey,
                    trimmedReason,
                    actorAdminId,
                    correlationId,
                    RuntimeConfigErrorCodes.ValidationFailed,
                    "Read-only floor field cannot be reset.",
                    ct).ConfigureAwait(false);

                return Result<ServiceConfigSectionDto>.Failure(
                    RuntimeConfigErrorCodes.ValidationFailed,
                    $"Configuration field '{section.SectionKey}:{field.FieldKey}' is read-only and cannot be reset.");
            }
        }

        IReadOnlySet<string>? excludedFieldKeys = field is null
            ? section.Fields.Where(f => f.IsReadOnly).Select(f => f.FieldKey).ToHashSet(StringComparer.OrdinalIgnoreCase)
            : null;

        var preMutationOverrides = await store.LoadAllAsync(ct).ConfigureAwait(false);
        var postMutationMap = preMutationOverrides.ToDictionary(
            o => (o.SectionKey, o.FieldKey),
            o => o,
            SectionFieldTupleComparer.Instance);
        if (field is not null)
        {
            postMutationMap.Remove((section.SectionKey, field.FieldKey));
        }
        else
        {
            var keysToRemove = postMutationMap.Keys
                .Where(k => string.Equals(k.SectionKey, section.SectionKey, StringComparison.OrdinalIgnoreCase)
                            && (excludedFieldKeys is null || !excludedFieldKeys.Contains(k.FieldKey)))
                .ToArray();
            foreach (var key in keysToRemove)
            {
                postMutationMap.Remove(key);
            }
        }

        ServiceConfigSectionState updatedState;
        var nowUtc = timeProvider.GetUtcNow();
        var auditEntry = new AdminAuditEntry
        {
            Id = Guid.NewGuid(),
            ServiceName = catalog.ServiceName,
            ActorAdminId = actorAdminId,
            Action = "config.reset",
            TargetType = "ServiceConfig",
            TargetId = field is not null ? $"{section.SectionKey}:{field.FieldKey}" : section.SectionKey,
            Reason = trimmedReason,
            RedactedDiffSummary = field is not null ? $"reset {field.FieldKey}" : "reset all section overrides",
            Outcome = AdminAuditOutcomes.Succeeded,
            CorrelationId = correlationId,
            OccurredAtUtc = nowUtc
        };
        Func<long, IReadOnlyList<object>> outboxMessagesFactory = version =>
            BuildOutboxMessages(section, version, auditEntry, postMutationMap, configuration, actorAdminId, nowUtc, correlationId);

        var mutationMetadata = new RuntimeConfigMutationMetadata(catalog.ServiceName, trimmedReason, correlationId);
        try
        {
            if (store.HandlesAtomicAuditAndOutbox)
            {
                updatedState = field is not null
                    ? await store.ResetFieldAtomicAsync(section.SectionKey, field.FieldKey, expectedVersion, auditEntry, outboxMessagesFactory, actorAdminId, nowUtc, mutationMetadata, ct).ConfigureAwait(false)
                    : await store.ResetSectionAtomicAsync(section.SectionKey, expectedVersion, auditEntry, outboxMessagesFactory, actorAdminId, nowUtc, excludedFieldKeys, mutationMetadata, ct).ConfigureAwait(false);
            }
            else
            {
                updatedState = field is not null
                    ? await store.ResetFieldAsync(section.SectionKey, field.FieldKey, expectedVersion, actorAdminId, nowUtc, mutationMetadata, ct).ConfigureAwait(false)
                    : await store.ResetSectionAsync(section.SectionKey, expectedVersion, actorAdminId, nowUtc, excludedFieldKeys, mutationMetadata, ct).ConfigureAwait(false);
            }
        }
        catch (RuntimeConfigConcurrencyException ex)
        {
            return Result<ServiceConfigSectionDto>.Failure(
                RuntimeConfigErrorCodes.ConcurrencyConflict,
                new { sectionKey = ex.SectionKey, expectedVersion = ex.ExpectedVersion, actualVersion = ex.ActualVersion });
        }

        var allOverrides = await store.LoadAllAsync(ct).ConfigureAwait(false);
        provider.ReloadFromOverrides(allOverrides);
        AdminTelemetryMetrics.RecordConfigReload(catalog.ServiceName, "admin_reset");

        var overrideMap = allOverrides.ToDictionary(
            o => (o.SectionKey, o.FieldKey),
            o => o,
            SectionFieldTupleComparer.Instance);
        var updatedDto = BuildSectionDto(section, updatedState, overrideMap, configuration);

        if (!store.HandlesAtomicAuditAndOutbox)
        {
            await auditWriter.WriteAsync(auditEntry, ct).ConfigureAwait(false);
            await TryDispatchInvalidationAsync(section.SectionKey, updatedState.Version, ct).ConfigureAwait(false);
            await TryPublishReadSyncFallbackAsync(updatedDto, auditEntry, nowUtc, correlationId, ct).ConfigureAwait(false);
        }

        return Result<ServiceConfigSectionDto>.Success(updatedDto);
    }

    private RuntimeConfigValidationResult ValidateAndSerialize(
        RuntimeConfigSectionDescriptor section,
        RuntimeConfigFieldDescriptor field,
        JsonElement rawValue,
        out string? serialized)
    {
        _ = validationContext;
        serialized = null;
        var isProduction = environment?.IsProduction() ?? false;

        switch (field.DataType)
        {
            case RuntimeConfigDataType.Boolean:
                if (rawValue.ValueKind is not (JsonValueKind.True or JsonValueKind.False))
                {
                    return RuntimeConfigValidationResult.Failure($"Field '{field.FieldKey}' requires a boolean value.");
                }

                serialized = JsonSerializer.Serialize(rawValue.GetBoolean());
                break;

            case RuntimeConfigDataType.Integer:
                if (rawValue.ValueKind != JsonValueKind.Number || !rawValue.TryGetInt64(out var intVal))
                {
                    return RuntimeConfigValidationResult.Failure($"Field '{field.FieldKey}' requires an integer value.");
                }

                if (field.MinValue.HasValue && intVal < field.MinValue.Value)
                {
                    return RuntimeConfigValidationResult.Failure($"Field '{field.FieldKey}' must be >= {field.MinValue.Value}.");
                }

                if (field.MaxValue.HasValue && intVal > field.MaxValue.Value)
                {
                    return RuntimeConfigValidationResult.Failure($"Field '{field.FieldKey}' must be <= {field.MaxValue.Value}.");
                }

                serialized = JsonSerializer.Serialize(intVal);
                break;

            case RuntimeConfigDataType.Decimal:
                if (rawValue.ValueKind != JsonValueKind.Number || !rawValue.TryGetDecimal(out var decVal))
                {
                    return RuntimeConfigValidationResult.Failure($"Field '{field.FieldKey}' requires a decimal value.");
                }

                if (field.MinValue.HasValue && decVal < field.MinValue.Value)
                {
                    return RuntimeConfigValidationResult.Failure($"Field '{field.FieldKey}' must be >= {field.MinValue.Value}.");
                }

                if (field.MaxValue.HasValue && decVal > field.MaxValue.Value)
                {
                    return RuntimeConfigValidationResult.Failure($"Field '{field.FieldKey}' must be <= {field.MaxValue.Value}.");
                }

                serialized = JsonSerializer.Serialize(decVal);
                break;

            case RuntimeConfigDataType.Enum:
                if (rawValue.ValueKind != JsonValueKind.String)
                {
                    return RuntimeConfigValidationResult.Failure($"Field '{field.FieldKey}' requires a string enum value.");
                }

                var enumText = rawValue.GetString()?.Trim();
                if (string.IsNullOrEmpty(enumText)
                    || field.AllowedValues is null
                    || !field.AllowedValues.Any(v => string.Equals(v, enumText, StringComparison.OrdinalIgnoreCase)))
                {
                    return RuntimeConfigValidationResult.Failure($"Field '{field.FieldKey}' value is outside allowed enum set.");
                }

                var canonicalEnum = field.AllowedValues.First(v => string.Equals(v, enumText, StringComparison.OrdinalIgnoreCase));
                serialized = JsonSerializer.Serialize(canonicalEnum);
                break;

            case RuntimeConfigDataType.String:
                if (rawValue.ValueKind != JsonValueKind.String)
                {
                    return RuntimeConfigValidationResult.Failure($"Field '{field.FieldKey}' requires a string value.");
                }

                var strVal = rawValue.GetString()?.Trim() ?? string.Empty;
                var semanticResult = field.ValidatorKind switch
                {
                    RuntimeConfigValidatorKind.HttpsPublicUrl =>
                        RuntimeConfigValidators.ValidateHttpsPublicUrl(strVal, allowLocalhostLoopback: !isProduction),
                    RuntimeConfigValidatorKind.AllowedOrigin =>
                        RuntimeConfigValidators.ValidateAllowedOrigin(strVal, isProduction),
                    RuntimeConfigValidatorKind.PublicDnsHostname =>
                        RuntimeConfigValidators.ValidatePublicDnsHostname(strVal),
                    RuntimeConfigValidatorKind.NonEmptyString =>
                        RuntimeConfigValidators.ValidateNonEmptyString(strVal, field.FieldKey),
                    _ => RuntimeConfigValidationResult.Success()
                };

                if (!semanticResult.IsValid)
                {
                    return semanticResult;
                }

                serialized = JsonSerializer.Serialize(strVal);
                break;

            case RuntimeConfigDataType.StringArray:
                if (!TryParseStringArray(rawValue, out var items, out var parseError))
                {
                    return RuntimeConfigValidationResult.Failure(parseError!);
                }

                if (field.ValidatorKind == RuntimeConfigValidatorKind.AllowedOrigin && items.Count == 0)
                {
                    return RuntimeConfigValidationResult.Failure($"Field '{field.FieldKey}' requires at least one valid origin.");
                }

                foreach (var item in items)
                {
                    var itemResult = field.ValidatorKind switch
                    {
                        RuntimeConfigValidatorKind.HttpsPublicUrl =>
                            RuntimeConfigValidators.ValidateHttpsPublicUrl(item, allowLocalhostLoopback: !isProduction),
                        RuntimeConfigValidatorKind.AllowedOrigin =>
                            RuntimeConfigValidators.ValidateAllowedOrigin(item, isProduction),
                        RuntimeConfigValidatorKind.PublicDnsHostname =>
                            RuntimeConfigValidators.ValidatePublicDnsHostname(item),
                        RuntimeConfigValidatorKind.NonEmptyString =>
                            RuntimeConfigValidators.ValidateNonEmptyString(item, field.FieldKey),
                        _ => string.IsNullOrWhiteSpace(item)
                            ? RuntimeConfigValidationResult.Failure($"Field '{field.FieldKey}' must not contain empty values.")
                            : RuntimeConfigValidationResult.Success()
                    };

                    if (!itemResult.IsValid)
                    {
                        return itemResult;
                    }
                }

                serialized = JsonSerializer.Serialize(items);
                break;

            default:
                return RuntimeConfigValidationResult.Failure($"Unsupported field data type '{field.DataType}'.");
        }

        if (fieldValidators is not null)
        {
            foreach (var validator in fieldValidators)
            {
                if (validator is null || !validator.CanValidate(section, field))
                {
                    continue;
                }

                var customResult = validator.Validate(section, field, rawValue);
                if (!customResult.IsValid)
                {
                    serialized = null;
                    return RuntimeConfigValidationResult.Failure(customResult.ErrorMessage ?? "Validation failed.");
                }
            }
        }

        return RuntimeConfigValidationResult.Success();
    }

    private static bool TryParseStringArray(
        JsonElement rawValue,
        out List<string> items,
        out string? error)
    {
        items = [];
        error = null;

        if (rawValue.ValueKind == JsonValueKind.Array)
        {
            foreach (var element in rawValue.EnumerateArray())
            {
                if (element.ValueKind != JsonValueKind.String)
                {
                    error = "All elements in a StringArray field must be strings.";
                    return false;
                }

                var trimmed = element.GetString()?.Trim();
                if (string.IsNullOrEmpty(trimmed))
                {
                    error = "StringArray entries must not be empty.";
                    return false;
                }

                items.Add(trimmed);
            }

            return true;
        }

        if (rawValue.ValueKind == JsonValueKind.String)
        {
            var text = rawValue.GetString()?.Trim() ?? string.Empty;
            if (text.Length == 0)
            {
                return true;
            }

            foreach (var segment in text.Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries))
            {
                items.Add(segment);
            }

            return true;
        }

        error = "StringArray field requires a JSON array of strings or a comma-separated string.";
        return false;
    }

    private ServiceConfigSectionDto BuildSectionDto(
        RuntimeConfigSectionDescriptor section,
        ServiceConfigSectionState? state,
        Dictionary<(string SectionKey, string FieldKey), ServiceConfigOverride> overrideMap,
        IConfiguration? configuration)
    {
        var fields = new List<ServiceConfigFieldDto>(section.Fields.Count);
        var hasOverrides = false;

        foreach (var field in section.Fields)
        {
            var baselineRaw = baseline.GetBaselineRawValue(section.SectionKey, field.FieldKey);
            var baselineElement = RawStringToJsonElement(field.DataType, baselineRaw);
            var isOverridden = overrideMap.TryGetValue((section.SectionKey, field.FieldKey), out var ov);
            if (isOverridden)
            {
                hasOverrides = true;
            }

            JsonElement effectiveElement;
            if (ov is not null)
            {
                using var parsed = JsonDocument.Parse(ov.SerializedValue);
                effectiveElement = parsed.RootElement.Clone();
            }
            else if (configuration is not null)
            {
                if (field.DataType == RuntimeConfigDataType.StringArray)
                {
                    var arr = RuntimeConfigBaselineSnapshot.ReadConfigurationStringArray(
                        configuration,
                        $"{section.SectionKey}:{field.FieldKey}");
                    effectiveElement = JsonSerializer.SerializeToElement(arr);
                }
                else
                {
                    var currentRaw = configuration[$"{section.SectionKey}:{field.FieldKey}"];
                    effectiveElement = RawStringToJsonElement(field.DataType, currentRaw);
                }
            }
            else
            {
                effectiveElement = baselineElement;
            }

            fields.Add(new ServiceConfigFieldDto(
                field.FieldKey,
                field.DisplayName,
                field.Description,
                field.DataType.ToString(),
                effectiveElement,
                baselineElement,
                isOverridden,
                field.MinValue,
                field.MaxValue,
                field.AllowedValues,
                field.RequiresConfirmation,
                field.IsReadOnly));
        }

        return new ServiceConfigSectionDto(
            section.ServiceName,
            section.SectionKey,
            section.EffectiveRouteSlug,
            section.DisplayName,
            section.Description,
            state?.Version ?? 0,
            hasOverrides,
            state?.UpdatedAtUtc,
            fields);
    }

    private static JsonElement RawStringToJsonElement(RuntimeConfigDataType dataType, string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw))
        {
            return JsonSerializer.SerializeToElement<string?>(null);
        }

        return dataType switch
        {
            RuntimeConfigDataType.Boolean when bool.TryParse(raw, out var b) => JsonSerializer.SerializeToElement(b),
            RuntimeConfigDataType.Integer when long.TryParse(raw, NumberStyles.Integer, CultureInfo.InvariantCulture, out var l) => JsonSerializer.SerializeToElement(l),
            RuntimeConfigDataType.Decimal when decimal.TryParse(raw, NumberStyles.Number, CultureInfo.InvariantCulture, out var d) => JsonSerializer.SerializeToElement(d),
            RuntimeConfigDataType.StringArray => ParseStringArrayElement(raw),
            _ => JsonSerializer.SerializeToElement(raw)
        };
    }

    private static JsonElement ParseStringArrayElement(string raw)
    {
        var trimmed = raw.Trim();
        if (trimmed.StartsWith('['))
        {
            try
            {
                using var doc = JsonDocument.Parse(trimmed);
                if (doc.RootElement.ValueKind == JsonValueKind.Array)
                {
                    return doc.RootElement.Clone();
                }
            }
            catch (JsonException)
            {
                // Fall back to comma-separated split.
            }
        }

        var parts = trimmed.Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);
        return JsonSerializer.SerializeToElement(parts);
    }

    private async Task RecordRejectedProbeAsync(
        string sectionKey,
        string fieldKey,
        string reason,
        Guid actorAdminId,
        string correlationId,
        string errorCode,
        string details,
        CancellationToken ct)
    {
        logger.LogWarning(
            "Rejected runtime configuration mutation probe: Service={ServiceName} Section={SectionKey} Field={FieldKey} ErrorCode={ErrorCode} ActorAdminId={ActorAdminId} CorrelationId={CorrelationId}",
            catalog.ServiceName,
            sectionKey,
            fieldKey,
            errorCode,
            actorAdminId,
            correlationId);

        AdminTelemetryMetrics.RecordConfigRejection(catalog.ServiceName, sectionKey, errorCode);

        await auditWriter.WriteAsync(new AdminAuditEntry
        {
            Id = Guid.NewGuid(),
            ServiceName = catalog.ServiceName,
            ActorAdminId = actorAdminId,
            Action = "config.update_rejected",
            TargetType = "ServiceConfig",
            TargetId = $"{sectionKey}:{fieldKey}",
            Reason = reason,
            RedactedDiffSummary = TruncateSummary($"rejected:{errorCode}:{details}"),
            Outcome = AdminAuditOutcomes.Rejected,
            CorrelationId = correlationId,
            OccurredAtUtc = timeProvider.GetUtcNow()
        }, ct).ConfigureAwait(false);
    }

    private IReadOnlyList<object> BuildOutboxMessages(
        RuntimeConfigSectionDescriptor section,
        long version,
        AdminAuditEntry auditEntry,
        Dictionary<(string SectionKey, string FieldKey), ServiceConfigOverride> postMutationMap,
        IConfiguration? configuration,
        Guid actorAdminId,
        DateTimeOffset nowUtc,
        string correlationId)
    {
        var messages = new List<object>();
        if (InvalidationEventFactory is not null)
        {
            messages.Add(InvalidationEventFactory(
                catalog.ServiceName,
                "Config",
                section.SectionKey,
                version,
                nowUtc,
                correlationId));
        }

        if (_readSyncFactories.Count > 0)
        {
            var synthesizedState = new ServiceConfigSectionState
            {
                SectionKey = section.SectionKey,
                Version = version,
                UpdatedAtUtc = nowUtc,
                UpdatedByAdminId = actorAdminId
            };
            var updatedSectionDto = BuildSectionDto(section, synthesizedState, postMutationMap, configuration: null);
            foreach (var factory in _readSyncFactories)
            {
                var readSyncMessages = factory.CreateReadSyncMessages(updatedSectionDto, auditEntry, nowUtc, correlationId);
                if (readSyncMessages is { Count: > 0 })
                {
                    messages.AddRange(readSyncMessages);
                }
            }
        }

        return messages;
    }

    private async Task TryPublishReadSyncFallbackAsync(
        ServiceConfigSectionDto updatedSectionDto,
        AdminAuditEntry auditEntry,
        DateTimeOffset nowUtc,
        string correlationId,
        CancellationToken ct)
    {
        if (eventBus is null || _readSyncFactories.Count == 0)
        {
            return;
        }

        foreach (var factory in _readSyncFactories)
        {
            var readSyncMessages = factory.CreateReadSyncMessages(updatedSectionDto, auditEntry, nowUtc, correlationId);
            foreach (var msg in readSyncMessages)
            {
                if (msg is IIntegrationEvent integrationEvent)
                {
                    await PublishIntegrationEventAsync(eventBus, integrationEvent, ct).ConfigureAwait(false);
                }
            }
        }
    }

    private static Task PublishIntegrationEventAsync(
        IEventBus eventBus,
        IIntegrationEvent integrationEvent,
        CancellationToken ct) =>
        eventBus.PublishAsync((dynamic)integrationEvent, ct);

    private async Task TryDispatchInvalidationAsync(string sectionKey, long version, CancellationToken ct)
    {
        try
        {
            await invalidationDispatcher.DispatchInvalidationAsync(catalog.ServiceName, sectionKey, version, ct).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogWarning(
                ex,
                "Failed to dispatch runtime config invalidation for {ServiceName}/{SectionKey} v{Version}; local reload succeeded.",
                catalog.ServiceName,
                sectionKey,
                version);
        }
    }

    private static string TruncateSummary(string text) =>
        text.Length <= 4000 ? text : text[..4000];

    private sealed class SectionFieldTupleComparer : IEqualityComparer<(string SectionKey, string FieldKey)>
    {
        public static readonly SectionFieldTupleComparer Instance = new();

        public bool Equals((string SectionKey, string FieldKey) x, (string SectionKey, string FieldKey) y) =>
            string.Equals(x.SectionKey, y.SectionKey, StringComparison.OrdinalIgnoreCase)
            && string.Equals(x.FieldKey, y.FieldKey, StringComparison.OrdinalIgnoreCase);

        public int GetHashCode((string SectionKey, string FieldKey) obj) =>
            HashCode.Combine(
                StringComparer.OrdinalIgnoreCase.GetHashCode(obj.SectionKey),
                StringComparer.OrdinalIgnoreCase.GetHashCode(obj.FieldKey));
    }
}
