using EntraSample.Events.Domain.Entities;
using EntraSample.Events.Domain.Enums;

namespace EntraSample.Events.Data.Repositories.Interfaces;

/// <summary>
/// Data layer: the persistence contract for event programs (Constitution Article III). Adds
/// the named catalogue query on top of the generic repository operations; the service layer
/// depends on this interface, never on EF Core.
/// </summary>
public interface IEventProgramRepository : IDatabaseRepository<EventProgram, Guid>
{
    /// <summary>
    /// Returns one page of the catalogue ordered by start date descending (FR-005), optionally
    /// filtered by status (FR-006) and by a case-insensitive substring match on title or
    /// location (FR-007), together with the total number of matching programs.
    /// </summary>
    /// <param name="status">When set, only programs with exactly this status are returned.</param>
    /// <param name="search">When set, only programs whose title or location contains this text (case-insensitively) are returned.</param>
    /// <param name="page">The 1-based page number. Pages beyond the last yield an empty list.</param>
    /// <param name="pageSize">How many programs per page.</param>
    /// <param name="cancellationToken">Cancels the operation.</param>
    Task<(IReadOnlyList<EventProgram> Items, int TotalCount)> SearchAsync(
        EventProgramStatus? status,
        string? search,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default);
}
