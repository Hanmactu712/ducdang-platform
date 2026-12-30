using System.Diagnostics;
using OpenTelemetry;

namespace DucDang.Platform.Hosting.Observability;

/// <summary>
/// OpenTelemetry activity processor scrubbing sensitive headers, query strings, and credential tags prior to span export.
/// </summary>
/// <remarks>
/// Thread safety: stateless and safe for singleton registration inside OpenTelemetry tracer providers (Constitution VII).
/// </remarks>
public sealed class RedactingActivityProcessor : BaseProcessor<Activity>
{
    private const string RequestHeaderPrefix = "http.request.header.";
    private const string ResponseHeaderPrefix = "http.response.header.";

    /// <summary>Redacts sensitive tags on <paramref name="data"/> immediately before export.</summary>
    /// <param name="data">Completed tracing activity.</param>
    public override void OnEnd(Activity data)
    {
        if (data is null)
        {
            return;
        }

        foreach (var (key, value) in data.TagObjects.ToArray())
        {
            if (string.IsNullOrWhiteSpace(key) || value is null)
            {
                continue;
            }

            if (key.StartsWith(RequestHeaderPrefix, StringComparison.OrdinalIgnoreCase))
            {
                if (PlatformRedactionRules.IsSensitiveHeader(key[RequestHeaderPrefix.Length..]))
                {
                    data.SetTag(key, PlatformRedactionRules.RedactedValue);
                }

                continue;
            }

            if (key.StartsWith(ResponseHeaderPrefix, StringComparison.OrdinalIgnoreCase))
            {
                if (PlatformRedactionRules.IsSensitiveHeader(key[ResponseHeaderPrefix.Length..]))
                {
                    data.SetTag(key, PlatformRedactionRules.RedactedValue);
                }

                continue;
            }

            if ((string.Equals(key, "url.query", StringComparison.OrdinalIgnoreCase)
                 || string.Equals(key, "http.target", StringComparison.OrdinalIgnoreCase)
                 || string.Equals(key, "url.full", StringComparison.OrdinalIgnoreCase))
                && value is string rawUrl)
            {
                var qIdx = rawUrl.IndexOf('?');
                if (qIdx >= 0)
                {
                    data.SetTag(key, rawUrl[..qIdx] + PlatformRedactionRules.RedactQueryString(rawUrl[qIdx..]));
                }
                else if (string.Equals(key, "url.query", StringComparison.OrdinalIgnoreCase))
                {
                    data.SetTag(key, PlatformRedactionRules.RedactQueryString(rawUrl));
                }

                continue;
            }

            if (PlatformRedactionRules.ShouldRedactProperty(key))
            {
                data.SetTag(key, PlatformRedactionRules.RedactedValue);
            }
        }
    }
}
