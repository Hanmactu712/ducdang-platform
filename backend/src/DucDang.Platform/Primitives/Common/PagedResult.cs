namespace DucDang.Platform.Primitives.Common;

/// <summary>
/// Immutable paginated result envelope for bounded list queries.
/// </summary>
/// <typeparam name="T">Item type contained in the page.</typeparam>
/// <param name="Items">Read-only slice of items for the current page.</param>
/// <param name="TotalCount">Total number of matching items across all pages.</param>
/// <param name="Page">One-based page index.</param>
/// <param name="PageSize">Configured maximum number of items per page.</param>
/// <remarks>
/// Always returns an empty list rather than <see langword="null"/> when no items match.
/// </remarks>
public sealed record PagedResult<T>(
    IReadOnlyList<T> Items,
    int TotalCount,
    int Page,
    int PageSize)
{
    /// <summary>Total number of pages computed from <see cref="TotalCount"/> and <see cref="PageSize"/>.</summary>
    public int TotalPages => PageSize <= 0 ? 0 : (int)Math.Ceiling((double)TotalCount / PageSize);

    /// <summary>Indicates whether a subsequent page exists.</summary>
    public bool HasNextPage => Page < TotalPages;

    /// <summary>Indicates whether a preceding page exists.</summary>
    public bool HasPreviousPage => Page > 1;

    /// <summary>Creates an empty paginated result with no items.</summary>
    /// <param name="page">One-based page index.</param>
    /// <param name="pageSize">Maximum items per page.</param>
    /// <returns>Empty <see cref="PagedResult{T}"/> instance.</returns>
    public static PagedResult<T> Empty(int page = 1, int pageSize = 20) =>
        new([], 0, page, pageSize);
}
