using System.Globalization;
using System.Text.Json;
using DucDang.Platform.Primitives.Application.Admin;
using HotChocolate;

namespace DucDang.Platform.Read.GraphQL;

/// <summary>
/// GraphQL projection for a single non-secret runtime configuration field conforming to
/// the admin GraphQL schema contract.
/// </summary>
/// <remarks>
/// Part of the unified <c>DucDang.Platform</c> library.
/// </remarks>
[GraphQLName("ServiceConfigFieldDto")]
public sealed record AdminConfigFieldDto(
    string FieldKey,
    string DisplayName,
    string Description,
    string DataType,
    string EffectiveValue,
    string DefaultValue,
    bool IsOverridden,
    string? MinValue,
    string? MaxValue,
    IReadOnlyList<string> AllowedValues,
    bool RequiresConfirmation,
    bool IsReadOnly = false);

/// <summary>
/// GraphQL projection for a curated non-secret runtime configuration section conforming to
/// the admin GraphQL schema contract.
/// </summary>
[GraphQLName("ServiceConfigSectionDto")]
public sealed record AdminConfigSectionDto(
    string ServiceName,
    string SectionKey,
    string DisplayName,
    string Description,
    IReadOnlyList<AdminConfigFieldDto> Fields,
    bool HasOverrides,
    DateTimeOffset? UpdatedAtUtc,
    long Version);

/// <summary>
/// Maps internal <see cref="ServiceConfigSectionDto"/> snapshots to stable GraphQL contract types.
/// </summary>
public static class AdminConfigGraphQlMapper
{
    /// <summary>To Graph Ql.</summary>
    /// <param name="sections">sections.</param>
    /// <returns>Operation result.</returns>
    public static IReadOnlyList<AdminConfigSectionDto> ToGraphQl(IReadOnlyList<ServiceConfigSectionDto> sections) =>
        sections.Select(ToGraphQl).ToList();

    /// <summary>To Graph Ql.</summary>
    /// <param name="section">section.</param>
    /// <returns>Operation result.</returns>
    public static AdminConfigSectionDto ToGraphQl(ServiceConfigSectionDto section) =>
        new(
            ServiceName: section.ServiceName,
            SectionKey: section.SectionKey,
            DisplayName: section.DisplayName,
            Description: section.Description,
            Fields: section.Fields.Select(f => new AdminConfigFieldDto(
                FieldKey: f.FieldKey,
                DisplayName: f.DisplayName,
                Description: f.Description,
                DataType: f.DataType,
                EffectiveValue: FormatScalar(f.EffectiveValue),
                DefaultValue: FormatScalar(f.BaselineValue),
                IsOverridden: f.IsOverridden,
                MinValue: f.MinValue?.ToString(CultureInfo.InvariantCulture),
                MaxValue: f.MaxValue?.ToString(CultureInfo.InvariantCulture),
                AllowedValues: f.AllowedValues ?? [],
                RequiresConfirmation: f.RequiresConfirmation,
                IsReadOnly: f.IsReadOnly)).ToList(),
            HasOverrides: section.HasOverrides,
            UpdatedAtUtc: section.UpdatedAtUtc,
            Version: section.Version);

    private static string FormatScalar(JsonElement element) => element.ValueKind switch
    {
        JsonValueKind.String => element.GetString() ?? string.Empty,
        JsonValueKind.Null or JsonValueKind.Undefined => string.Empty,
        JsonValueKind.True => "true",
        JsonValueKind.False => "false",
        _ => element.GetRawText()
    };
}
