using EntraSample.Events.Data.Repositories.Interfaces;
using EntraSample.Events.Domain.Entities;
using EntraSample.Events.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace EntraSample.Events.Data.Repositories.Database;

/// <summary>
/// Data layer: the EF Core implementation of <see cref="IEventProgramRepository"/>. Query
/// shaping (ordering, paging) happens here so no <see cref="IQueryable{T}"/> crosses a layer
/// boundary (Constitution Article III).
/// </summary>
public class EventProgramRepository : BaseRepository<EventProgram, Guid>, IEventProgramRepository
{
    /// <summary>Creates the repository over the given context.</summary>
    /// <param name="context">The EF Core context, supplied by the Data layer's DI module.</param>
    public EventProgramRepository(ApplicationDbContext context)
        : base(context)
    {
    }

    /// <inheritdoc />
    public async Task<(IReadOnlyList<EventProgram> Items, int TotalCount)> SearchAsync(
        EventProgramStatus? status,
        string? search,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default)
    {
        IQueryable<EventProgram> query = Context.EventPrograms;

        if (status.HasValue)
        {
            query = query.Where(program => program.Status == status.Value);
        }

        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.ToLower();
            query = query.Where(program =>
                program.Title.ToLower().Contains(term) || program.Location.ToLower().Contains(term));
        }

        query = query.OrderByDescending(program => program.StartsAt);

        var totalCount = await query.CountAsync(cancellationToken);
        var items = await query
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(cancellationToken);

        return (items, totalCount);
    }
}
