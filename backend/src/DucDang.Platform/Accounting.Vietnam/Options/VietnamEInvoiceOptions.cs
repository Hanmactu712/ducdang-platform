using System.Text.Json;
using DucDang.Platform.Accounting.Vietnam.Domain;
using DucDang.Platform.Primitives.Application.Admin;

namespace DucDang.Platform.Accounting.Vietnam.Options;

/// <summary>
/// Configuration options for Vietnam Decree 123/2020 &amp; 70/2025 e-invoicing.
/// </summary>
/// <remarks>
/// Configuration section: <c>Accounting:VietnamEInvoice</c>.
/// <see cref="TemplateCode"/>, <see cref="InvoiceSeries"/>, and <see cref="DefaultVatTier"/> support audited live annual rollover.
/// </remarks>
public sealed class VietnamEInvoiceOptions
{
    /// <summary>Configuration section name (<c>Accounting:VietnamEInvoice</c>).</summary>
    public const string SectionName = "Accounting:VietnamEInvoice";

    /// <summary>Active provider (<c>Sandbox</c> or <c>ViettelSInvoice</c>).</summary>
    public string Provider { get; set; } = "Sandbox";

    /// <summary>Enterprise seller tax code (<c>MST</c>).</summary>
    public string SellerTaxCode { get; set; } = string.Empty;

    /// <summary>Registered seller legal name.</summary>
    public string SellerLegalName { get; set; } = string.Empty;

    /// <summary>Registered seller business address.</summary>
    public string SellerAddress { get; set; } = string.Empty;

    /// <summary>Default invoice line item description.</summary>
    public string DefaultLineItemName { get; set; } = string.Empty;

    /// <summary>Default invoice line item unit.</summary>
    public string DefaultLineItemUnit { get; set; } = string.Empty;

    /// <summary>Active invoice template code (<c>Mẫu số</c>, live-overridable).</summary>
    public string TemplateCode { get; set; } = "1C26TAA";

    /// <summary>Active invoice series (<c>Ký hiệu</c>, live-overridable).</summary>
    public string InvoiceSeries { get; set; } = "K26TAA";

    /// <summary>Default VAT tier (live-overridable).</summary>
    public VietnamVatTier DefaultVatTier { get; set; } = VietnamVatTier.Ten;

    /// <summary>Tax calendar timezone (default <c>Asia/Ho_Chi_Minh</c>).</summary>
    public string TaxTimeZone { get; set; } = "Asia/Ho_Chi_Minh";

    /// <summary>Maximum days post-settlement allowed for buyer replacement (default 7).</summary>
    public int DefaultReplacementCutoffDays { get; set; } = 7;

    /// <summary>Fallback VND rate per 1 USD/USDT when live bank FX fetch fails.</summary>
    public decimal FallbackUsdToVndRate { get; set; } = 25_500m;

    /// <summary>Secret HMAC key verifying inbound provider callbacks (never stored in runtime overrides).</summary>
    public string? CallbackSigningSecret { get; set; }
}

/// <summary>
/// Runtime configuration validator enforcing valid annual rollover values for <c>TemplateCode</c>, <c>InvoiceSeries</c>, and <c>DefaultVatTier</c>.
/// </summary>
/// <remarks>
/// Part of the unified <c>DucDang.Platform</c> library.
/// </remarks>
public sealed class VietnamEInvoiceRuntimeConfigValidator : IRuntimeConfigFieldValidator
{
    /// <inheritdoc />
    public bool CanValidate(RuntimeConfigSectionDescriptor section, RuntimeConfigFieldDescriptor field) =>
        string.Equals(section.SectionKey, VietnamEInvoiceOptions.SectionName, StringComparison.OrdinalIgnoreCase);

    /// <inheritdoc />
    public RuntimeConfigValidationOutcome Validate(RuntimeConfigSectionDescriptor section, RuntimeConfigFieldDescriptor field, JsonElement rawValue)
    {
        var key = field.FieldKey;
        if (string.Equals(key, "TemplateCode", StringComparison.OrdinalIgnoreCase)
            || string.Equals(key, "InvoiceSeries", StringComparison.OrdinalIgnoreCase))
        {
            var str = rawValue.ValueKind == JsonValueKind.String ? rawValue.GetString() : null;
            return !string.IsNullOrWhiteSpace(str) && str.Length <= 32
                ? RuntimeConfigValidationOutcome.Success()
                : RuntimeConfigValidationOutcome.Failure($"{key} must be a non-empty string up to 32 characters.");
        }

        if (string.Equals(key, "DefaultVatTier", StringComparison.OrdinalIgnoreCase))
        {
            var str = rawValue.ValueKind == JsonValueKind.String ? rawValue.GetString() : null;
            return Enum.TryParse<VietnamVatTier>(str, ignoreCase: true, out _)
                ? RuntimeConfigValidationOutcome.Success()
                : RuntimeConfigValidationOutcome.Failure("DefaultVatTier must be one of Zero, Five, Eight, Ten, Kct.");
        }

        return RuntimeConfigValidationOutcome.Success();
    }
}
