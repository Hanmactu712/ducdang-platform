using System.Text;
using System.Text.Json;
using DucDang.Platform.Hosting.Common;
using DucDang.Platform.Hosting.Configuration;
using DucDang.Platform.Hosting.Observability;
using DucDang.Platform.Primitives.Application.Admin;
using DucDang.Platform.Primitives.Common;
using Microsoft.AspNetCore.Http;

namespace DucDang.Platform.Hosting.Exports;

/// <summary>
/// Streams bounded (<c>&lt;= 50,000</c> rows, <c>&lt;= 90</c> days) CSV/JSONL exports with required
/// <c>X-Admin-Reason</c> header validation, RFC 4180 formula-injection neutralization,
/// HTTP <c>400</c> RFC 7807 <c>application/problem+json</c> rejections,
/// <c>Content-Disposition</c> + <c>X-Correlation-Id</c> headers, and <see cref="AdminAuditEntry"/> recording.
/// </summary>
/// <remarks>
/// Part of the unified <c>DucDang.Platform</c> library.
/// </remarks>
public sealed class BoundedAdminExportWriter(IAdminAuditWriter auditWriter, TimeProvider timeProvider)
{
    private static readonly JsonSerializerOptions s_jsonlOptions = new(JsonSerializerDefaults.Web)
    {
        WriteIndented = false
    };

    private static readonly char[] s_formulaTriggerChars = ['=', '+', '-', '@', '\t', '\r', '\n'];
    private static readonly TimeSpan s_auditCommitTimeout = TimeSpan.FromSeconds(10);

    /// <summary>Write Async.</summary>
    /// <param name="httpContext">http Context.</param>
    /// <param name="request">request.</param>
    /// <param name="matchedCount">matched Count.</param>
    /// <param name="rows">rows.</param>
    /// <param name="csvColumns">csv Columns.</param>
    /// <param name="csvRowSelector">csv Row Selector.</param>
    /// <param name="ct">ct.</param>
    /// <returns>Operation result.</returns>
    public async Task<bool> WriteAsync<T>(
        HttpContext httpContext,
        BoundedExportRequest request,
        int matchedCount,
        IAsyncEnumerable<T> rows,
        IReadOnlyList<string> csvColumns,
        Func<T, IReadOnlyList<string?>> csvRowSelector,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(httpContext);
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(rows);
        ArgumentNullException.ThrowIfNull(csvColumns);
        ArgumentNullException.ThrowIfNull(csvRowSelector);

        var correlationId = !string.IsNullOrWhiteSpace(request.CorrelationId)
            ? request.CorrelationId
            : CorrelationContext.GetOrCreate();

        var reasonHeader = httpContext.Request.Headers[BoundedExportConstants.ReasonHeaderName].ToString().Trim();
        if (string.IsNullOrWhiteSpace(reasonHeader) || reasonHeader.Length > BoundedExportConstants.MaxReasonLength)
        {
            await WriteErrorAsync(
                httpContext,
                correlationId,
                ExportErrorCodes.ValidationFailed,
                $"Header '{BoundedExportConstants.ReasonHeaderName}' is required (1..{BoundedExportConstants.MaxReasonLength} characters).",
                extensions: null,
                request,
                ct).ConfigureAwait(false);
            return false;
        }

        if (request.ToUtc < request.FromUtc || (request.ToUtc - request.FromUtc) > TimeSpan.FromDays(BoundedExportConstants.DefaultMaxQueryWindowDays))
        {
            await WriteErrorAsync(
                httpContext,
                correlationId,
                ExportErrorCodes.QueryWindowExceeded,
                $"Export date window must not exceed {BoundedExportConstants.DefaultMaxQueryWindowDays} days.",
                new Dictionary<string, object?>
                {
                    ["maxDays"] = BoundedExportConstants.DefaultMaxQueryWindowDays
                },
                request,
                ct).ConfigureAwait(false);
            return false;
        }

        var effectiveMaxRows = request.MaxRowsOverride is > 0
            ? request.MaxRowsOverride.Value
            : BoundedExportConstants.DefaultMaxExportRows;

        if (matchedCount > effectiveMaxRows)
        {
            await WriteErrorAsync(
                httpContext,
                correlationId,
                ExportErrorCodes.RowLimitExceeded,
                $"Matched row count ({matchedCount}) exceeds maximum allowed ({effectiveMaxRows}). Narrow filters before exporting.",
                new Dictionary<string, object?>
                {
                    ["matchedCount"] = matchedCount,
                    ["maxRows"] = effectiveMaxRows
                },
                request,
                ct).ConfigureAwait(false);
            return false;
        }

        var normalizedFormat = request.Format.Trim().ToLowerInvariant();
        if (normalizedFormat is not ("csv" or "jsonl"))
        {
            await WriteErrorAsync(
                httpContext,
                correlationId,
                ExportErrorCodes.ValidationFailed,
                "Export format must be 'csv' or 'jsonl'.",
                extensions: null,
                request,
                ct).ConfigureAwait(false);
            return false;
        }

        var safeService = SanitizeFileSegment(request.ServiceName);
        var safeResource = SanitizeFileSegment(request.ResourceName);
        var timestamp = timeProvider.GetUtcNow().ToString("yyyyMMddTHHmmssZ");
        var fileName = $"{safeService}-{safeResource}-{timestamp}.{normalizedFormat}";

        httpContext.Response.StatusCode = StatusCodes.Status200OK;
        httpContext.Response.Headers["X-Correlation-Id"] = correlationId;
        httpContext.Response.Headers.ContentDisposition = $"attachment; filename=\"{fileName}\"";
        httpContext.Response.ContentType = normalizedFormat == "csv"
            ? "text/csv; charset=utf-8"
            : "application/x-ndjson; charset=utf-8";

        await using var writer = new StreamWriter(httpContext.Response.Body, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false), bufferSize: 16 * 1024, leaveOpen: true);

        if (normalizedFormat == "csv")
        {
            await writer.WriteLineAsync(string.Join(",", csvColumns.Select(EscapeCsvCell))).ConfigureAwait(false);
        }

        var writtenRows = 0;
        var outcome = AdminAuditOutcomes.Succeeded;
        var canceledSuffix = string.Empty;
        try
        {
            await foreach (var row in rows.WithCancellation(ct).ConfigureAwait(false))
            {
                writtenRows++;
                if (writtenRows > effectiveMaxRows)
                {
                    throw new InvalidOperationException(
                        $"Export stream exceeded maximum row cap of {effectiveMaxRows} rows.");
                }

                if (normalizedFormat == "csv")
                {
                    var cells = csvRowSelector(row);
                    await writer.WriteLineAsync(string.Join(",", cells.Select(EscapeCsvCell))).ConfigureAwait(false);
                }
                else
                {
                    var jsonLine = JsonSerializer.Serialize(row, s_jsonlOptions);
                    await writer.WriteLineAsync(jsonLine).ConfigureAwait(false);
                }
            }

            await writer.FlushAsync(CancellationToken.None).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            outcome = AdminAuditOutcomes.Failed;
            canceledSuffix = ";canceled=true";
            throw;
        }
        finally
        {
            using var auditCts = new CancellationTokenSource(s_auditCommitTimeout);
            await auditWriter.WriteAsync(new AdminAuditEntry
            {
                Id = Guid.NewGuid(),
                ServiceName = request.ServiceName,
                ActorAdminId = request.ActorAdminId,
                Action = "export.generated",
                TargetType = "Export",
                TargetId = request.ResourceName,
                Reason = reasonHeader,
                RedactedDiffSummary = $"format={normalizedFormat};rowCount={writtenRows};fromUtc={request.FromUtc:O};toUtc={request.ToUtc:O}"
                    + (string.IsNullOrWhiteSpace(request.FilterSummary) ? string.Empty : $";filter={request.FilterSummary}")
                    + canceledSuffix,
                Outcome = outcome,
                CorrelationId = correlationId,
                OccurredAtUtc = timeProvider.GetUtcNow()
            }, auditCts.Token).ConfigureAwait(false);
        }

        return true;
    }

    internal static string EscapeCsvCell(string? value)
    {
        if (string.IsNullOrEmpty(value))
        {
            return string.Empty;
        }

        var neutralized = value;
        var trimmed = value.TrimStart();
        if (s_formulaTriggerChars.Contains(neutralized[0])
            || (trimmed.Length > 0 && s_formulaTriggerChars.Contains(trimmed[0])))
        {
            neutralized = "'" + neutralized;
        }

        var requiresQuotes = neutralized.IndexOfAny([',', '"', '\n', '\r']) >= 0;
        if (!requiresQuotes)
        {
            return neutralized;
        }

        return $"\"{neutralized.Replace("\"", "\"\"", StringComparison.Ordinal)}\"";
    }

    private static string SanitizeFileSegment(string value)
    {
        var chars = value
            .Trim()
            .ToLowerInvariant()
            .Select(c => char.IsLetterOrDigit(c) || c == '-' ? c : '-')
            .ToArray();
        return new string(chars).Trim('-');
    }

    private static async Task WriteErrorAsync(
        HttpContext httpContext,
        string correlationId,
        string errorCode,
        string detail,
        IDictionary<string, object?>? extensions,
        BoundedExportRequest request,
        CancellationToken ct)
    {
        AdminTelemetryMetrics.RecordExportRejection(request.ServiceName, request.ResourceName, errorCode);
        httpContext.Response.Headers["X-Correlation-Id"] = correlationId;
        await httpContext.WriteProblemDetailsAsync(
            errorCode: errorCode,
            detail: detail,
            statusCode: StatusCodes.Status400BadRequest,
            extensions: extensions,
            cancellationToken: ct).ConfigureAwait(false);
    }
}
