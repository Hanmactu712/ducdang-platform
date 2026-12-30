using System.Text.Json;

namespace DucDang.Platform.Primitives.Application.Admin;

/// <summary>
/// Machine-readable error codes emitted by live runtime configuration operations.
/// </summary>
/// <remarks>
/// Part of the unified <c>DucDang.Platform</c> library.
/// </remarks>
public static class RuntimeConfigErrorCodes
{
    /// <summary>Requested field is not registered in the allow-listed catalog.</summary>
    public const string FieldNotManaged = "CONFIG_FIELD_NOT_MANAGED";

    /// <summary>Optimistic concurrency version mismatch on section update.</summary>
    public const string ConcurrencyConflict = "CONCURRENCY_CONFLICT";

    /// <summary>Field value failed schema or domain validation.</summary>
    public const string ValidationFailed = "VALIDATION_FAILED";

    /// <summary>Attempted runtime override of a secret-managed key.</summary>
    public const string SecretKeyOverrideForbidden = "SECRET_KEY_OVERRIDE_FORBIDDEN";
}

/// <summary>
/// Supported scalar types for cataloged non-secret runtime configuration fields.
/// </summary>
/// <remarks>
/// Part of the unified <c>DucDang.Platform</c> library.
/// </remarks>
public enum RuntimeConfigDataType
{
    /// <summary>UTF-8 string value.</summary>
    String = 0,

    /// <summary>64-bit integer value.</summary>
    Integer = 1,

    /// <summary>Exact decimal value.</summary>
    Decimal = 2,

    /// <summary>Boolean flag.</summary>
    Boolean = 3,

    /// <summary>Allow-listed enum value.</summary>
    Enum = 4,

    /// <summary>Array of UTF-8 strings.</summary>
    StringArray = 5
}

/// <summary>
/// Built-in semantic validators enforced by core runtime configuration guards.
/// </summary>
/// <remarks>
/// Part of the unified <c>DucDang.Platform</c> library.
/// </remarks>
public enum RuntimeConfigValidatorKind
{
    /// <summary>No built-in semantic validator beyond type/range checks.</summary>
    None = 0,

    /// <summary>Requires a valid public HTTPS URL.</summary>
    HttpsPublicUrl = 1,

    /// <summary>Requires a valid CORS origin without trailing wildcards.</summary>
    AllowedOrigin = 2,

    /// <summary>Requires a valid public DNS hostname.</summary>
    PublicDnsHostname = 3,

    /// <summary>Requires a non-empty trimmed string.</summary>
    NonEmptyString = 4
}

/// <summary>
/// Validation outcome returned by <see cref="IRuntimeConfigFieldValidator"/>.
/// </summary>
/// <param name="IsValid">True when the candidate value passes validation.</param>
/// <param name="ErrorMessage">Diagnostic failure message when invalid.</param>
/// <remarks>
/// Part of the unified <c>DucDang.Platform</c> library.
/// </remarks>
public sealed record RuntimeConfigValidationOutcome(bool IsValid, string? ErrorMessage = null)
{
    /// <summary>Creates a successful validation outcome.</summary>
    /// <returns>Valid outcome.</returns>
    public static RuntimeConfigValidationOutcome Success() => new(true, null);

    /// <summary>Creates a failed validation outcome with <paramref name="message"/>.</summary>
    /// <param name="message">Diagnostic validation error message.</param>
    /// <returns>Invalid outcome.</returns>
    public static RuntimeConfigValidationOutcome Failure(string message) => new(false, message);
}

/// <summary>
/// Extension point enabling modules and services to enforce domain-specific validation on runtime overrides.
/// </summary>
/// <remarks>
/// Part of the unified <c>DucDang.Platform</c> library.
/// </remarks>
public interface IRuntimeConfigFieldValidator
{
    /// <summary>Indicates whether this validator applies to the target field.</summary>
    /// <param name="section">Section descriptor.</param>
    /// <param name="field">Field descriptor.</param>
    /// <returns><see langword="true"/> when this validator should execute.</returns>
    bool CanValidate(RuntimeConfigSectionDescriptor section, RuntimeConfigFieldDescriptor field);

    /// <summary>Validates the candidate JSON value for the target field.</summary>
    /// <param name="section">Section descriptor.</param>
    /// <param name="field">Field descriptor.</param>
    /// <param name="rawValue">Raw JSON element to validate.</param>
    /// <returns>Validation outcome.</returns>
    RuntimeConfigValidationOutcome Validate(
        RuntimeConfigSectionDescriptor section,
        RuntimeConfigFieldDescriptor field,
        JsonElement rawValue);
}

/// <summary>
/// Produces domain-specific read-sync integration events emitted atomically alongside runtime config mutations.
/// </summary>
/// <remarks>
/// Part of the unified <c>DucDang.Platform</c> library.
/// </remarks>
public interface IRuntimeConfigReadSyncMessageFactory
{
    /// <summary>Builds read-sync integration events for the post-mutation section and audit entry.</summary>
    /// <param name="updatedSection">Post-mutation section snapshot.</param>
    /// <param name="auditEntry">Recorded admin audit entry.</param>
    /// <param name="occurredOnUtc">UTC event timestamp.</param>
    /// <param name="correlationId">Trace correlation ID.</param>
    /// <returns>Zero or more integration event payloads.</returns>
    IReadOnlyList<object> CreateReadSyncMessages(
        ServiceConfigSectionDto updatedSection,
        AdminAuditEntry auditEntry,
        DateTimeOffset occurredOnUtc,
        string correlationId);
}

/// <summary>
/// Allows each service to declare secret-managed configuration keys blocked from plaintext JSON and live overrides.
/// </summary>
/// <remarks>
/// Part of the unified <c>DucDang.Platform</c> library.
/// </remarks>
public interface IServiceSecretKeyProvider
{
    /// <summary>Configuration keys treated as secrets forbidden as plaintext literals outside Dev/Test.</summary>
    IReadOnlyCollection<string> SecretKeys { get; }

    /// <summary>Additional exact configuration keys forbidden from live runtime overrides.</summary>
    IReadOnlyCollection<string> ExactForbiddenOverrideKeys => [];
}

/// <summary>
/// Shared persistence entity representing one active non-secret runtime configuration override.
/// </summary>
/// <remarks>
/// Exempt from <c>readonly record struct</c> ID wrappers under Constitution B2.
/// </remarks>
public sealed class ServiceConfigOverride
{
    /// <summary>Override row identifier.</summary>
    public Guid Id { get; set; }

    /// <summary>Owning configuration section key.</summary>
    public string SectionKey { get; set; } = string.Empty;

    /// <summary>Colon-delimited configuration field key.</summary>
    public string FieldKey { get; set; } = string.Empty;

    /// <summary>JSON-serialized non-secret override value.</summary>
    public string SerializedValue { get; set; } = string.Empty;

    /// <summary>UTC timestamp of last mutation.</summary>
    public DateTimeOffset UpdatedAtUtc { get; set; }

    /// <summary>Acting administrator GUID.</summary>
    public Guid UpdatedByAdminId { get; set; }
}

/// <summary>
/// Section-level monotonic optimistic concurrency state for runtime configuration overrides.
/// </summary>
/// <remarks>
/// Exempt from <c>readonly record struct</c> ID wrappers under Constitution B2. Never deleted on reset so versions never regress.
/// </remarks>
public sealed class ServiceConfigSectionState
{
    /// <summary>Configuration section key.</summary>
    public string SectionKey { get; set; } = string.Empty;

    /// <summary>Monotonically incrementing version counter.</summary>
    public long Version { get; set; }

    /// <summary>UTC timestamp of last change.</summary>
    public DateTimeOffset UpdatedAtUtc { get; set; }

    /// <summary>Acting administrator GUID.</summary>
    public Guid UpdatedByAdminId { get; set; }
}

/// <summary>
/// Compile-time metadata descriptor for an allow-listed non-secret runtime configuration field.
/// </summary>
/// <param name="FieldKey">Colon-delimited configuration key.</param>
/// <param name="DisplayName">Human-readable label.</param>
/// <param name="Description">Operator description.</param>
/// <param name="DataType">Scalar data type.</param>
/// <param name="MinValue">Optional inclusive minimum numeric bound.</param>
/// <param name="MaxValue">Optional inclusive maximum numeric bound.</param>
/// <param name="AllowedValues">Optional allow-listed enum values.</param>
/// <param name="RequiresConfirmation">True if UI should prompt confirmation before saving.</param>
/// <param name="ValidatorKind">Built-in semantic validator.</param>
/// <param name="IsReadOnly">True for display-only keys.</param>
/// <param name="CustomValidatorKey">Optional custom validator routing key.</param>
/// <remarks>
/// Part of the unified <c>DucDang.Platform</c> library.
/// </remarks>
public sealed record RuntimeConfigFieldDescriptor(
    string FieldKey,
    string DisplayName,
    string Description,
    RuntimeConfigDataType DataType,
    decimal? MinValue = null,
    decimal? MaxValue = null,
    IReadOnlyList<string>? AllowedValues = null,
    bool RequiresConfirmation = false,
    RuntimeConfigValidatorKind ValidatorKind = RuntimeConfigValidatorKind.None,
    bool IsReadOnly = false,
    string? CustomValidatorKey = null);

/// <summary>
/// Compile-time metadata descriptor for an allow-listed runtime configuration section.
/// </summary>
/// <param name="ServiceName">Owning service name.</param>
/// <param name="SectionKey">Configuration section path.</param>
/// <param name="DisplayName">Human-readable label.</param>
/// <param name="Description">Operator description.</param>
/// <param name="Fields">Allow-listed fields inside the section.</param>
/// <param name="RouteSlug">Optional URL route slug override.</param>
/// <remarks>
/// Part of the unified <c>DucDang.Platform</c> library.
/// </remarks>
public sealed record RuntimeConfigSectionDescriptor(
    string ServiceName,
    string SectionKey,
    string DisplayName,
    string Description,
    IReadOnlyList<RuntimeConfigFieldDescriptor> Fields,
    string? RouteSlug = null)
{
    /// <summary>Normalized lowercase hyphenated route slug.</summary>
    public string EffectiveRouteSlug =>
        !string.IsNullOrWhiteSpace(RouteSlug)
            ? RouteSlug
            : SectionKey.Replace(':', '-').ToLowerInvariant();
}

/// <summary>
/// Per-service allow-listed runtime configuration catalog.
/// </summary>
/// <remarks>
/// Part of the unified <c>DucDang.Platform</c> library.
/// </remarks>
public interface IRuntimeConfigCatalog
{
    /// <summary>Owning service identifier.</summary>
    string ServiceName { get; }

    /// <summary>Registered manageable configuration sections.</summary>
    IReadOnlyList<RuntimeConfigSectionDescriptor> Sections { get; }
}

/// <summary>
/// Lookup helpers for <see cref="IRuntimeConfigCatalog"/>.
/// </summary>
/// <remarks>
/// Part of the unified <c>DucDang.Platform</c> library.
/// </remarks>
public static class RuntimeConfigCatalogExtensions
{
    /// <summary>Finds a section descriptor by section key or route slug.</summary>
    /// <param name="catalog">Target catalog.</param>
    /// <param name="sectionKeyOrSlug">Section key or slug.</param>
    /// <returns>Matching descriptor or <see langword="null"/>.</returns>
    public static RuntimeConfigSectionDescriptor? FindSection(this IRuntimeConfigCatalog catalog, string sectionKeyOrSlug)
    {
        ArgumentNullException.ThrowIfNull(catalog);
        if (string.IsNullOrWhiteSpace(sectionKeyOrSlug))
        {
            return null;
        }

        var normalized = sectionKeyOrSlug.Trim();
        return catalog.Sections.FirstOrDefault(s =>
            string.Equals(s.SectionKey, normalized, StringComparison.OrdinalIgnoreCase)
            || string.Equals(s.EffectiveRouteSlug, normalized, StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>Finds a field descriptor within <paramref name="section"/>.</summary>
    /// <param name="section">Section descriptor.</param>
    /// <param name="fieldKey">Colon-delimited field key.</param>
    /// <returns>Matching descriptor or <see langword="null"/>.</returns>
    public static RuntimeConfigFieldDescriptor? FindField(this RuntimeConfigSectionDescriptor section, string fieldKey)
    {
        ArgumentNullException.ThrowIfNull(section);
        if (string.IsNullOrWhiteSpace(fieldKey))
        {
            return null;
        }

        var normalized = fieldKey.Trim();
        return section.Fields.FirstOrDefault(f =>
            string.Equals(f.FieldKey, normalized, StringComparison.OrdinalIgnoreCase));
    }
}

/// <summary>
/// Raised when a runtime configuration update conflicts with the persisted section version.
/// </summary>
/// <remarks>
/// Part of the unified <c>DucDang.Platform</c> library.
/// </remarks>
public sealed class RuntimeConfigConcurrencyException : Exception
{
    /// <summary>Section key experiencing the conflict.</summary>
    public string SectionKey { get; }

    /// <summary>Caller's expected version.</summary>
    public long ExpectedVersion { get; }

    /// <summary>Current persisted version.</summary>
    public long ActualVersion { get; }

    /// <summary>Initializes a new concurrency conflict exception.</summary>
    /// <param name="sectionKey">Section key.</param>
    /// <param name="expectedVersion">Expected version.</param>
    /// <param name="actualVersion">Persisted version.</param>
    public RuntimeConfigConcurrencyException(string sectionKey, long expectedVersion, long actualVersion)
        : base($"Runtime configuration concurrency conflict for section '{sectionKey}'. Expected version {expectedVersion}, actual {actualVersion}.")
    {
        SectionKey = sectionKey;
        ExpectedVersion = expectedVersion;
        ActualVersion = actualVersion;
    }
}

/// <summary>
/// Metadata accompanying runtime configuration mutation requests.
/// </summary>
/// <param name="ServiceName">Owning service identifier.</param>
/// <param name="Reason">Mandatory operator reason.</param>
/// <param name="CorrelationId">Trace correlation ID.</param>
/// <remarks>
/// Part of the unified <c>DucDang.Platform</c> library.
/// </remarks>
public sealed record RuntimeConfigMutationMetadata(string ServiceName, string Reason, string CorrelationId);

/// <summary>
/// Context supplied to transactional runtime configuration mutation hooks.
/// </summary>
/// <param name="ServiceName">Owning service name.</param>
/// <param name="SectionKey">Mutated section key.</param>
/// <param name="FieldKey">Optional single mutated field key.</param>
/// <param name="Operation">Operation identifier.</param>
/// <param name="AdminId">Acting administrator GUID.</param>
/// <param name="Reason">Operator reason.</param>
/// <param name="CorrelationId">Trace correlation ID.</param>
/// <param name="NewVersion">Resulting monotonic version.</param>
/// <param name="OccurredAtUtc">UTC timestamp.</param>
/// <remarks>
/// Part of the unified <c>DucDang.Platform</c> library.
/// </remarks>
public sealed record RuntimeConfigMutationContext(
    string ServiceName,
    string SectionKey,
    string? FieldKey,
    string Operation,
    Guid AdminId,
    string Reason,
    string CorrelationId,
    long NewVersion,
    DateTimeOffset OccurredAtUtc);

/// <summary>
/// Optional batch-read interface loading all section concurrency states in a single roundtrip.
/// </summary>
/// <remarks>
/// Part of the unified <c>DucDang.Platform</c> library.
/// </remarks>
public interface IBatchRuntimeConfigSectionStateReader
{
    /// <summary>Loads all persisted section states keyed by section key.</summary>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>Dictionary of section states.</returns>
    Task<IReadOnlyDictionary<string, ServiceConfigSectionState>> LoadAllSectionStatesAsync(CancellationToken ct = default);
}

/// <summary>
/// Per-service persistence port for runtime configuration overrides and optimistic version states.
/// </summary>
/// <remarks>
/// Part of the unified <c>DucDang.Platform</c> library.
/// </remarks>
public interface IRuntimeConfigOverrideStore
{
    /// <summary>Loads all active configuration overrides.</summary>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>Read-only list of overrides.</returns>
    Task<IReadOnlyList<ServiceConfigOverride>> LoadAllAsync(CancellationToken ct = default);

    /// <summary>Retrieves the concurrency state for <paramref name="sectionKey"/>.</summary>
    /// <param name="sectionKey">Section key.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>Persisted state or <see langword="null"/> if never mutated.</returns>
    Task<ServiceConfigSectionState?> GetSectionStateAsync(string sectionKey, CancellationToken ct = default);

    /// <summary>Atomically upserts overrides for a section enforcing <paramref name="expectedVersion"/>.</summary>
    /// <param name="sectionKey">Section key.</param>
    /// <param name="expectedVersion">Expected optimistic version.</param>
    /// <param name="serializedValues">Map of field keys to JSON-serialized values.</param>
    /// <param name="adminId">Acting administrator GUID.</param>
    /// <param name="nowUtc">UTC timestamp.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>Updated section state.</returns>
    Task<ServiceConfigSectionState> UpsertAsync(
        string sectionKey,
        long expectedVersion,
        IReadOnlyDictionary<string, string> serializedValues,
        Guid adminId,
        DateTimeOffset nowUtc,
        CancellationToken ct = default);

    /// <summary>Atomically upserts overrides with optional mutation metadata.</summary>
    /// <param name="sectionKey">Section key.</param>
    /// <param name="expectedVersion">Expected optimistic version.</param>
    /// <param name="serializedValues">Map of field keys to JSON-serialized values.</param>
    /// <param name="adminId">Acting administrator GUID.</param>
    /// <param name="nowUtc">UTC timestamp.</param>
    /// <param name="metadata">Optional mutation metadata.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>Updated section state.</returns>
    Task<ServiceConfigSectionState> UpsertAsync(
        string sectionKey,
        long expectedVersion,
        IReadOnlyDictionary<string, string> serializedValues,
        Guid adminId,
        DateTimeOffset nowUtc,
        RuntimeConfigMutationMetadata? metadata,
        CancellationToken ct = default) =>
        UpsertAsync(sectionKey, expectedVersion, serializedValues, adminId, nowUtc, ct);

    /// <summary>Resets a single overridden field back to baseline configuration.</summary>
    /// <param name="sectionKey">Section key.</param>
    /// <param name="fieldKey">Field key.</param>
    /// <param name="expectedVersion">Expected optimistic version.</param>
    /// <param name="adminId">Acting administrator GUID.</param>
    /// <param name="nowUtc">UTC timestamp.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>Updated section state.</returns>
    Task<ServiceConfigSectionState> ResetFieldAsync(
        string sectionKey,
        string fieldKey,
        long expectedVersion,
        Guid adminId,
        DateTimeOffset nowUtc,
        CancellationToken ct = default);

    /// <summary>Resets a single overridden field back to baseline configuration with optional metadata.</summary>
    /// <param name="sectionKey">Section key.</param>
    /// <param name="fieldKey">Field key.</param>
    /// <param name="expectedVersion">Expected optimistic version.</param>
    /// <param name="adminId">Acting administrator GUID.</param>
    /// <param name="nowUtc">UTC timestamp.</param>
    /// <param name="metadata">Optional mutation metadata.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>Updated section state.</returns>
    Task<ServiceConfigSectionState> ResetFieldAsync(
        string sectionKey,
        string fieldKey,
        long expectedVersion,
        Guid adminId,
        DateTimeOffset nowUtc,
        RuntimeConfigMutationMetadata? metadata,
        CancellationToken ct = default) =>
        ResetFieldAsync(sectionKey, fieldKey, expectedVersion, adminId, nowUtc, ct);

    /// <summary>Resets all overrides within a section back to baseline configuration.</summary>
    /// <param name="sectionKey">Section key.</param>
    /// <param name="expectedVersion">Expected optimistic version.</param>
    /// <param name="adminId">Acting administrator GUID.</param>
    /// <param name="nowUtc">UTC timestamp.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>Updated section state.</returns>
    Task<ServiceConfigSectionState> ResetSectionAsync(
        string sectionKey,
        long expectedVersion,
        Guid adminId,
        DateTimeOffset nowUtc,
        CancellationToken ct = default);

    /// <summary>Resets all overrides within a section excluding protected keys and accepting optional metadata.</summary>
    /// <param name="sectionKey">Section key.</param>
    /// <param name="expectedVersion">Expected optimistic version.</param>
    /// <param name="adminId">Acting administrator GUID.</param>
    /// <param name="nowUtc">UTC timestamp.</param>
    /// <param name="excludedFieldKeys">Optional read-only/excluded field keys.</param>
    /// <param name="metadata">Optional mutation metadata.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>Updated section state.</returns>
    Task<ServiceConfigSectionState> ResetSectionAsync(
        string sectionKey,
        long expectedVersion,
        Guid adminId,
        DateTimeOffset nowUtc,
        IReadOnlySet<string>? excludedFieldKeys,
        RuntimeConfigMutationMetadata? metadata = null,
        CancellationToken ct = default) =>
        ResetSectionAsync(sectionKey, expectedVersion, adminId, nowUtc, ct);

    /// <summary>Indicates whether the store commits audit entries and outbox messages atomically with overrides.</summary>
    bool HandlesAtomicAuditAndOutbox => false;

    /// <summary>Upserts overrides atomically alongside an audit entry and outbox messages.</summary>
    /// <param name="sectionKey">Section key.</param>
    /// <param name="expectedVersion">Expected version.</param>
    /// <param name="serializedValues">Field overrides.</param>
    /// <param name="auditEntry">Audit record.</param>
    /// <param name="outboxMessagesFactory">Factory receiving the newly allocated section version.</param>
    /// <param name="adminId">Acting admin GUID.</param>
    /// <param name="nowUtc">UTC timestamp.</param>
    /// <param name="metadata">Optional mutation metadata.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>Updated section state.</returns>
    Task<ServiceConfigSectionState> UpsertAtomicAsync(
        string sectionKey,
        long expectedVersion,
        IReadOnlyDictionary<string, string> serializedValues,
        AdminAuditEntry auditEntry,
        Func<long, IReadOnlyList<object>> outboxMessagesFactory,
        Guid adminId,
        DateTimeOffset nowUtc,
        RuntimeConfigMutationMetadata? metadata = null,
        CancellationToken ct = default) =>
        UpsertAsync(sectionKey, expectedVersion, serializedValues, adminId, nowUtc, ct);

    /// <summary>Resets a single field atomically alongside an audit entry and outbox messages.</summary>
    /// <param name="sectionKey">Section key.</param>
    /// <param name="fieldKey">Field key.</param>
    /// <param name="expectedVersion">Expected version.</param>
    /// <param name="auditEntry">Audit record.</param>
    /// <param name="outboxMessagesFactory">Factory receiving the newly allocated section version.</param>
    /// <param name="adminId">Acting admin GUID.</param>
    /// <param name="nowUtc">UTC timestamp.</param>
    /// <param name="metadata">Optional mutation metadata.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>Updated section state.</returns>
    Task<ServiceConfigSectionState> ResetFieldAtomicAsync(
        string sectionKey,
        string fieldKey,
        long expectedVersion,
        AdminAuditEntry auditEntry,
        Func<long, IReadOnlyList<object>> outboxMessagesFactory,
        Guid adminId,
        DateTimeOffset nowUtc,
        RuntimeConfigMutationMetadata? metadata = null,
        CancellationToken ct = default) =>
        ResetFieldAsync(sectionKey, fieldKey, expectedVersion, adminId, nowUtc, ct);

    /// <summary>Resets a section atomically alongside an audit entry and outbox messages.</summary>
    /// <param name="sectionKey">Section key.</param>
    /// <param name="expectedVersion">Expected version.</param>
    /// <param name="auditEntry">Audit record.</param>
    /// <param name="outboxMessagesFactory">Factory receiving the newly allocated section version.</param>
    /// <param name="adminId">Acting admin GUID.</param>
    /// <param name="nowUtc">UTC timestamp.</param>
    /// <param name="excludedFieldKeys">Optional read-only/excluded field keys.</param>
    /// <param name="metadata">Optional mutation metadata.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>Updated section state.</returns>
    Task<ServiceConfigSectionState> ResetSectionAtomicAsync(
        string sectionKey,
        long expectedVersion,
        AdminAuditEntry auditEntry,
        Func<long, IReadOnlyList<object>> outboxMessagesFactory,
        Guid adminId,
        DateTimeOffset nowUtc,
        IReadOnlySet<string>? excludedFieldKeys = null,
        RuntimeConfigMutationMetadata? metadata = null,
        CancellationToken ct = default) =>
        ResetSectionAsync(sectionKey, expectedVersion, adminId, nowUtc, ct);
}

/// <summary>
/// Broadcasts cross-replica runtime override invalidation events (<c>&lt;= 5s</c> propagation).
/// </summary>
/// <remarks>
/// Part of the unified <c>DucDang.Platform</c> library.
/// </remarks>
public interface IRuntimeConfigInvalidationDispatcher
{
    /// <summary>Dispatches a section-level cache invalidation notification.</summary>
    /// <param name="serviceName">Target service name.</param>
    /// <param name="sectionKey">Invalidated section key.</param>
    /// <param name="version">New monotonic version.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>Task completing once dispatched.</returns>
    Task DispatchInvalidationAsync(string serviceName, string sectionKey, long version, CancellationToken ct = default);

    /// <summary>Dispatches a scope-level cache invalidation notification.</summary>
    /// <param name="serviceName">Target service name.</param>
    /// <param name="scope">Invalidation scope label.</param>
    /// <param name="sectionOrKey">Optional section or key identifier.</param>
    /// <param name="version">New monotonic version.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>Task completing once dispatched.</returns>
    Task DispatchScopeInvalidationAsync(
        string serviceName,
        string scope,
        string? sectionOrKey,
        long version,
        CancellationToken ct = default) => Task.CompletedTask;
}

/// <summary>
/// Read DTO describing a single runtime configuration field with baseline and effective values.
/// </summary>
/// <param name="FieldKey">Colon-delimited key.</param>
/// <param name="DisplayName">Human-readable label.</param>
/// <param name="Description">Field description.</param>
/// <param name="DataType">Scalar data type name.</param>
/// <param name="EffectiveValue">Current effective JSON value.</param>
/// <param name="BaselineValue">Static baseline JSON value.</param>
/// <param name="IsOverridden">True when overridden in the store.</param>
/// <param name="MinValue">Optional min numeric bound.</param>
/// <param name="MaxValue">Optional max numeric bound.</param>
/// <param name="AllowedValues">Optional enum allow-list.</param>
/// <param name="RequiresConfirmation">True if confirmation prompt required.</param>
/// <param name="IsReadOnly">True if read-only.</param>
/// <remarks>
/// Part of the unified <c>DucDang.Platform</c> library.
/// </remarks>
public sealed record ServiceConfigFieldDto(
    string FieldKey,
    string DisplayName,
    string Description,
    string DataType,
    JsonElement EffectiveValue,
    JsonElement BaselineValue,
    bool IsOverridden,
    decimal? MinValue,
    decimal? MaxValue,
    IReadOnlyList<string>? AllowedValues,
    bool RequiresConfirmation,
    bool IsReadOnly = false);

/// <summary>
/// Read DTO describing a runtime configuration section and its monotonic version.
/// </summary>
/// <param name="ServiceName">Owning service name.</param>
/// <param name="SectionKey">Section key.</param>
/// <param name="RouteSlug">URL route slug.</param>
/// <param name="DisplayName">Human-readable label.</param>
/// <param name="Description">Section description.</param>
/// <param name="Version">Monotonic concurrency version.</param>
/// <param name="HasOverrides">True when at least one field is overridden.</param>
/// <param name="UpdatedAtUtc">Optional UTC timestamp of last update.</param>
/// <param name="Fields">Field descriptors and effective values.</param>
/// <remarks>
/// Part of the unified <c>DucDang.Platform</c> library.
/// </remarks>
public sealed record ServiceConfigSectionDto(
    string ServiceName,
    string SectionKey,
    string RouteSlug,
    string DisplayName,
    string Description,
    long Version,
    bool HasOverrides,
    DateTimeOffset? UpdatedAtUtc,
    IReadOnlyList<ServiceConfigFieldDto> Fields);
