using HotChocolate;

namespace DucDang.Platform.Read.GraphQL;

/// <summary>
/// UTC bucket granularity emitted by cross-service dashboard summary queries.
/// </summary>
/// <remarks>
/// Part of the unified <c>DucDang.Platform</c> library.
/// </remarks>
public enum TrendGranularity
{
    /// <summary>Hourly.</summary>
    Hourly = 0,
    /// <summary>Daily.</summary>
    Daily = 1
}

/// <summary>
/// Single UTC-bucketed scalar observation rendered by trend chart components.
/// </summary>
public sealed record DashboardTimeBucketDto(DateTimeOffset BucketStartUtc, decimal Value);

/// <summary>
/// Currency-scoped UTC trend series for multi-currency financial charts.
/// </summary>
public sealed record CurrencyTrendSeriesDto(string Currency, IReadOnlyList<DashboardTimeBucketDto> Points);

/// <summary>
/// Shared window validation (`&lt;= 90d`) and deterministic UTC time-series bucketing
/// for <c>adminDashboardSummary</c> across all 5 microservices.
/// </summary>
/// <remarks>
/// Part of the unified <c>DucDang.Platform</c> library.
/// </remarks>
public static class AdminDashboardWindowHelper
{
    /// <summary>Max Window Days constant.</summary>
    public const int MaxWindowDays = 90;

    /// <summary>
    /// Enforces a positive window bounded by 90 days (`NFR-050-06`).
    /// </summary>
    public static void ValidateWindow(DateTimeOffset fromUtc, DateTimeOffset toUtc)
    {
        if (toUtc <= fromUtc)
        {
            throw new GraphQLException(
                ErrorBuilder.New()
                    .SetMessage("'toUtc' must be greater than 'fromUtc'.")
                    .SetCode("INVALID_DATE_RANGE")
                    .Build());
        }

        if ((toUtc - fromUtc) > TimeSpan.FromDays(MaxWindowDays))
        {
            throw new GraphQLException(
                ErrorBuilder.New()
                    .SetMessage($"Date window cannot exceed {MaxWindowDays} days.")
                    .SetCode(DucDang.Platform.Primitives.Application.Admin.ExportErrorCodes.QueryWindowExceeded)
                    .Build());
        }
    }

    /// <summary>
    /// Returns <see cref="TrendGranularity.Hourly"/> when window `&lt;= 48h`, otherwise <see cref="TrendGranularity.Daily"/>.
    /// </summary>
    public static TrendGranularity ResolveGranularity(DateTimeOffset fromUtc, DateTimeOffset toUtc) =>
        (toUtc - fromUtc) <= TimeSpan.FromHours(48)
            ? TrendGranularity.Hourly
            : TrendGranularity.Daily;

    /// <summary>
    /// Floors a timestamp to the start of its UTC hour or day bucket.
    /// </summary>
    public static DateTimeOffset FloorToBucket(DateTimeOffset timestampUtc, TrendGranularity granularity)
    {
        var utc = timestampUtc.ToUniversalTime();
        return granularity == TrendGranularity.Hourly
            ? new DateTimeOffset(utc.Year, utc.Month, utc.Day, utc.Hour, 0, 0, TimeSpan.Zero)
            : new DateTimeOffset(utc.Year, utc.Month, utc.Day, 0, 0, 0, TimeSpan.Zero);
    }

    /// <summary>
    /// Builds an ordered, zero-filled series of UTC buckets across [<paramref name="fromUtc"/>, <paramref name="toUtc"/>].
    /// </summary>
    public static IReadOnlyList<DashboardTimeBucketDto> BuildUtcBuckets(
        DateTimeOffset fromUtc,
        DateTimeOffset toUtc,
        TrendGranularity granularity,
        IEnumerable<(DateTimeOffset TimestampUtc, decimal Value)> observations)
    {
        var step = granularity == TrendGranularity.Hourly
            ? TimeSpan.FromHours(1)
            : TimeSpan.FromDays(1);

        var startBucket = FloorToBucket(fromUtc, granularity);
        var endBucket = FloorToBucket(toUtc, granularity);

        var buckets = new Dictionary<DateTimeOffset, decimal>();
        var orderedKeys = new List<DateTimeOffset>();
        for (var cursor = startBucket; cursor <= endBucket; cursor = cursor.Add(step))
        {
            buckets[cursor] = 0m;
            orderedKeys.Add(cursor);
        }

        foreach (var (ts, val) in observations)
        {
            var key = FloorToBucket(ts, granularity);
            if (buckets.TryGetValue(key, out var current))
            {
                buckets[key] = current + val;
            }
        }

        return orderedKeys
            .Select(k => new DashboardTimeBucketDto(k, buckets[k]))
            .ToList();
    }
}
