namespace EntraSample.Events.Api.Contracts;

/// <summary>
/// Api layer: one page of a catalogue listing with its paging metadata (FR-005). A request
/// beyond the last page yields an empty <paramref name="Items"/> list, not an error.
/// </summary>
/// <typeparam name="T">The item type carried by the page.</typeparam>
/// <param name="Items">The items on this page, possibly empty.</param>
/// <param name="Page">The 1-based page number that was served.</param>
/// <param name="PageSize">The page size that was applied.</param>
/// <param name="TotalCount">How many items match in total.</param>
/// <param name="TotalPages">How many pages exist at this page size.</param>
public sealed record PagedResponse<T>(
    IReadOnlyList<T> Items,
    int Page,
    int PageSize,
    int TotalCount,
    int TotalPages);
