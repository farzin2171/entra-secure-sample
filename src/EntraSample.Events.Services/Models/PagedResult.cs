namespace EntraSample.Events.Services.Models;

/// <summary>
/// Services layer: one page of results with its paging metadata, returned by catalogue
/// queries. The Api layer translates this into its <c>PagedResponse</c> contract.
/// </summary>
/// <typeparam name="T">The item type carried by the page.</typeparam>
/// <param name="Items">The items on this page, possibly empty.</param>
/// <param name="Page">The 1-based page number that was served.</param>
/// <param name="PageSize">The page size that was applied.</param>
/// <param name="TotalCount">How many items match in total.</param>
public sealed record PagedResult<T>(
    IReadOnlyList<T> Items,
    int Page,
    int PageSize,
    int TotalCount)
{
    /// <summary>How many pages exist at this page size, rounded up.</summary>
    public int TotalPages => (int)Math.Ceiling(TotalCount / (double)PageSize);
}
