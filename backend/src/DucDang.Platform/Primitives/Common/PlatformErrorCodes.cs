namespace DucDang.Platform.Primitives.Common;

/// <summary>
/// Canonical machine-readable RFC 7807 <c>errorCode</c> catalog shared across all platform modules.
/// </summary>
/// <remarks>
/// Clients map these stable codes to localized copy; never expose raw stack traces or internal schema names (Constitution VII, IX).
/// Services may define domain-specific error catalogs extending these platform defaults.
/// </remarks>
public static class PlatformErrorCodes
{
    /// <summary>Authentication failed or missing credentials (HTTP 401).</summary>
    public const string Unauthorized = "platform.unauthorized";

    /// <summary>Authorization policy denied access (HTTP 403).</summary>
    public const string Forbidden = "platform.forbidden";

    /// <summary>Request payload exceeded the configured body-size limit (HTTP 413).</summary>
    public const string PayloadTooLarge = "platform.payload_too_large";

    /// <summary>Caller exceeded the configured rate-limit quota (HTTP 429).</summary>
    public const string RateLimitExceeded = "platform.rate_limit_exceeded";

    /// <summary>Unhandled server fault (HTTP 500).</summary>
    public const string InternalError = "platform.internal_error";

    /// <summary>Request boundary validation failed (HTTP 400).</summary>
    public const string ValidationFailed = "platform.validation_failed";

    /// <summary>Bounded export matched row count exceeded the configured ceiling (HTTP 400).</summary>
    public const string ExportRowLimitExceeded = "EXPORT_ROW_LIMIT_EXCEEDED";

    /// <summary>Requested query or export date window exceeded the configured ceiling (HTTP 400).</summary>
    public const string QueryWindowExceeded = "QUERY_WINDOW_EXCEEDED";

    /// <summary>Requested page size exceeded the configured ceiling (HTTP 400).</summary>
    public const string PageSizeExceeded = "PAGE_SIZE_EXCEEDED";

    /// <summary>Requested list limit exceeded the configured ceiling (HTTP 400).</summary>
    public const string ListLimitExceeded = "LIST_LIMIT_EXCEEDED";

    /// <summary>Target read projection is still synchronizing after bounded wait (HTTP 409).</summary>
    public const string ResourceSyncing = "RESOURCE_SYNCING";

    /// <summary>Caller identity claims differ from local security epoch; force token refresh (HTTP 401).</summary>
    public const string TokenRefreshRequired = "TOKEN_REFRESH_REQUIRED";

    /// <summary>Caller account is deactivated and denied access to protected routes (HTTP 403).</summary>
    public const string UserDeactivated = "USER_DEACTIVATED";

    /// <summary>Caller account is in its 30-day deletion grace window and restricted from writes (HTTP 403).</summary>
    public const string AccountPendingDeletion = "ACCOUNT_PENDING_DELETION";

    /// <summary>Caller account has been permanently deleted or anonymized (HTTP 403).</summary>
    public const string UserDeleted = "USER_DELETED";

    /// <summary>Read-service domain catalog baseline has not yet hydrated (HTTP 503).</summary>
    public const string CatalogNotHydrated = "CATALOG_NOT_HYDRATED";

    /// <summary>Endpoint or field requires a permanent non-anonymous caller account (HTTP 403).</summary>
    public const string PermanentAccountRequired = "identity.permanent_account_required";

    /// <summary>Agent orchestration feature flag is currently disabled (HTTP 403).</summary>
    public const string AgentOrchestrationDisabled = "AGENT_ORCHESTRATION_DISABLED";

    /// <summary>Dual-token anti-CSRF validation failed on a cookie-authenticated mutation or form post (HTTP 403).</summary>
    public const string CsrfValidationFailed = "CSRF_VALIDATION_FAILED";

    /// <summary>Another request with the same <c>Idempotency-Key</c> is currently executing (HTTP 409).</summary>
    public const string IdempotencyInProgress = "IDEMPOTENCY_IN_PROGRESS";

    /// <summary>An <c>Idempotency-Key</c> was reused with a different request fingerprint (HTTP 422).</summary>
    public const string IdempotencyPayloadMismatch = "IDEMPOTENCY_PAYLOAD_MISMATCH";

    /// <summary>A required <c>Idempotency-Key</c> header was omitted on a protected command (HTTP 400).</summary>
    public const string IdempotencyKeyRequired = "IDEMPOTENCY_KEY_REQUIRED";

    /// <summary>An Apple or Google IAP receipt is already bound to a different user account (HTTP 409).</summary>
    public const string IapAccountMismatch = "IAP_ACCOUNT_MISMATCH";

    /// <summary>Provided corporate tax code failed enterprise MST validation (HTTP 422).</summary>
    public const string InvalidCorporateTaxCode = "INVALID_CORPORATE_TAX_CODE";

    /// <summary>Original e-invoice issuance is still awaiting tax authority confirmation (HTTP 409).</summary>
    public const string EInvoiceIssuanceInProgress = "EINVOICE_ISSUANCE_IN_PROGRESS";

    /// <summary>No matching e-invoice exists in a reviewable failure state for the requested action (HTTP 409).</summary>
    public const string EInvoiceNotInReviewState = "EINVOICE_NOT_IN_REVIEW_STATE";

    /// <summary>Replacement e-invoice request violates cutoff, refund, erasure, or one-time policy (HTTP 409).</summary>
    public const string EInvoiceReplacementNotAllowed = "EINVOICE_REPLACEMENT_NOT_ALLOWED";

    /// <summary>Outbound URL or resolved IP violated SSRF egress rules.</summary>
    public const string EgressBlocked = "EGRESS_BLOCKED";

    /// <summary>Uploaded file content failed leading magic-byte or UTF-8 signature verification.</summary>
    public const string InvalidFileSignature = "INVALID_FILE_SIGNATURE";

    /// <summary>Distributed dependency unavailable under strict fail-closed policy (HTTP 503).</summary>
    public const string DependencyUnavailable = "DEPENDENCY_UNAVAILABLE";
}
