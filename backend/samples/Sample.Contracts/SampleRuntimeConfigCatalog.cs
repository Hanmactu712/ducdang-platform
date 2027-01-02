using DucDang.Platform.Primitives.Application.Admin;

namespace Sample.Contracts;

/// <summary>
/// Allow-listed non-secret runtime configuration catalog shared by the sample hosts.
/// </summary>
/// <remarks>
/// Demonstrates <see cref="IRuntimeConfigCatalog"/> with audited live rollover for
/// <c>Accounting:VietnamEInvoice</c> fields and sample operational flags.
/// </remarks>
public sealed class SampleRuntimeConfigCatalog : IRuntimeConfigCatalog
{
    /// <summary>Configuration section key for Vietnam e-invoice settings.</summary>
    public const string EInvoiceSectionKey = "Accounting:VietnamEInvoice";

    /// <summary>Configuration section key for sample operational toggles.</summary>
    public const string SampleFeaturesSectionKey = "Sample:Features";

    private static readonly IReadOnlyList<RuntimeConfigSectionDescriptor> s_sections =
    [
        new(
            ServiceName: SampleTopologyCatalog.WriteServiceName,
            SectionKey: EInvoiceSectionKey,
            DisplayName: "Vietnam E-Invoice Settings",
            Description: "Non-secret statutory invoice template, series, and default VAT tier supporting audited annual rollover.",
            Fields:
            [
                new("TemplateCode", "Template Code", "Active invoice template code (Mẫu số).", RuntimeConfigDataType.String, ValidatorKind: RuntimeConfigValidatorKind.NonEmptyString),
                new("InvoiceSeries", "Invoice Series", "Active invoice series (Ký hiệu).", RuntimeConfigDataType.String, ValidatorKind: RuntimeConfigValidatorKind.NonEmptyString),
                new("DefaultVatTier", "Default VAT Tier", "Default VAT tier for direct seller orders.", RuntimeConfigDataType.Enum, AllowedValues: ["Zero", "Five", "Eight", "Ten", "Kct"])
            ],
            RouteSlug: "vietnam-einvoice"),
        new(
            ServiceName: SampleTopologyCatalog.WriteServiceName,
            SectionKey: SampleFeaturesSectionKey,
            DisplayName: "Sample Operational Flags",
            Description: "Live-overridable non-secret operational settings for the sample write host.",
            Fields:
            [
                new("AutoIssueEInvoice", "Auto-issue E-Invoice", "Automatically issue sandbox Vietnam e-invoice during order creation.", RuntimeConfigDataType.Boolean),
                new("MaxRefundWindowDays", "Max Refund Window (Days)", "Maximum days after order creation allowed for refunds.", RuntimeConfigDataType.Integer, MinValue: 1, MaxValue: 365)
            ],
            RouteSlug: "sample-features")
    ];

    /// <inheritdoc />
    public string ServiceName => SampleTopologyCatalog.WriteServiceName;

    /// <inheritdoc />
    public IReadOnlyList<RuntimeConfigSectionDescriptor> Sections => s_sections;
}

/// <summary>
/// Read-host runtime configuration catalog exposing read-only operational limits.
/// </summary>
/// <remarks>
/// Demonstrates registering a distinct <see cref="IRuntimeConfigCatalog"/> on <c>Sample.ReadHost</c>.
/// </remarks>
public sealed class SampleReadRuntimeConfigCatalog : IRuntimeConfigCatalog
{
    private static readonly IReadOnlyList<RuntimeConfigSectionDescriptor> s_sections =
    [
        new(
            ServiceName: SampleTopologyCatalog.ReadServiceName,
            SectionKey: "GraphQL",
            DisplayName: "GraphQL Read Limits",
            Description: "Read-only query depth and cost ceilings displayed in /graphql/admin.",
            Fields:
            [
                new("MaxExecutionDepth", "Max Execution Depth", "Maximum nested GraphQL selection depth.", RuntimeConfigDataType.Integer, MinValue: 1, MaxValue: 20, IsReadOnly: true),
                new("MaxOperationComplexity", "Max Operation Complexity", "Maximum HotChocolate field/type cost.", RuntimeConfigDataType.Integer, MinValue: 10, MaxValue: 2000, IsReadOnly: true)
            ],
            RouteSlug: "graphql")
    ];

    /// <inheritdoc />
    public string ServiceName => SampleTopologyCatalog.ReadServiceName;

    /// <inheritdoc />
    public IReadOnlyList<RuntimeConfigSectionDescriptor> Sections => s_sections;
}
