using EntraSample.Events.Data.Repositories.Interfaces;
using EntraSample.Events.Domain.Entities;
using EntraSample.Events.Domain.Enums;
using EntraSample.Events.Domain.Exceptions;
using EntraSample.Events.Services.Authorization;
using EntraSample.Events.Services.Interfaces;
using EntraSample.Events.Services.Models;

namespace EntraSample.Events.Services;

/// <summary>
/// Services layer: the business logic for the event programs catalogue. Stateless and
/// constructor-injected (Constitution Article IV). Orchestrates the repository and the domain
/// entity's behavior; consults <see cref="IEventProgramAuthorizationContext"/> before every
/// mutation so Phase 3's Entra ID integration swaps one registration and nothing else
/// (Article VIII).
/// </summary>
public sealed class EventProgramService : IEventProgramService
{
    private const int DefaultPageSize = 20;
    private const int MaxPageSize = 100;

    private readonly IEventProgramRepository _repository;
    private readonly IEventProgramAuthorizationContext _authorizationContext;

    /// <summary>Creates the service.</summary>
    /// <param name="repository">The event programs persistence contract.</param>
    /// <param name="authorizationContext">The authorization seam consulted before every mutation.</param>
    public EventProgramService(
        IEventProgramRepository repository,
        IEventProgramAuthorizationContext authorizationContext)
    {
        _repository = repository;
        _authorizationContext = authorizationContext;
    }

    /// <inheritdoc />
    public async Task<PagedResult<EventProgram>> SearchAsync(
        EventProgramStatus? status,
        string? search,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default)
    {
        page = Math.Max(page, 1);
        pageSize = pageSize < 1 ? DefaultPageSize : Math.Min(pageSize, MaxPageSize);

        var (items, totalCount) = await _repository.SearchAsync(status, search, page, pageSize, cancellationToken);

        return new PagedResult<EventProgram>(items, page, pageSize, totalCount);
    }

    /// <inheritdoc />
    public async Task<EventProgram> GetByIdAsync(Guid id, CancellationToken cancellationToken = default) =>
        await _repository.GetByIdAsync(id, cancellationToken)
        ?? throw new NotFoundException(nameof(EventProgram), id);

    /// <inheritdoc />
    public async Task<EventProgram> CreateAsync(
        string title,
        string? description,
        string location,
        int capacity,
        DateTimeOffset startsAt,
        DateTimeOffset endsAt,
        CancellationToken cancellationToken = default)
    {
        if (!_authorizationContext.CanEdit)
        {
            throw new ForbiddenException("The current caller may not create event programs.");
        }

        var program = EventProgram.Create(title, description, location, capacity, startsAt, endsAt);

        return await _repository.AddAsync(program, cancellationToken);
    }

    /// <inheritdoc />
    public async Task UpdateAsync(
        Guid id,
        string title,
        string? description,
        string location,
        int capacity,
        DateTimeOffset startsAt,
        DateTimeOffset endsAt,
        CancellationToken cancellationToken = default)
    {
        if (!_authorizationContext.CanEdit)
        {
            throw new ForbiddenException("The current caller may not edit event programs.");
        }

        var program = await _repository.GetByIdAsync(id, cancellationToken)
            ?? throw new NotFoundException(nameof(EventProgram), id);

        program.UpdateDetails(title, description, location, capacity, startsAt, endsAt);

        await _repository.UpdateAsync(program, cancellationToken);
    }

    /// <inheritdoc />
    public async Task PublishAsync(Guid id, CancellationToken cancellationToken = default)
    {
        if (!_authorizationContext.CanPublish)
        {
            throw new ForbiddenException("The current caller may not publish event programs.");
        }

        var program = await _repository.GetByIdAsync(id, cancellationToken)
            ?? throw new NotFoundException(nameof(EventProgram), id);

        program.Publish();

        await _repository.UpdateAsync(program, cancellationToken);
    }

    /// <inheritdoc />
    public async Task CancelAsync(Guid id, CancellationToken cancellationToken = default)
    {
        if (!_authorizationContext.CanEdit)
        {
            throw new ForbiddenException("The current caller may not cancel event programs.");
        }

        var program = await _repository.GetByIdAsync(id, cancellationToken)
            ?? throw new NotFoundException(nameof(EventProgram), id);

        program.Cancel();

        await _repository.UpdateAsync(program, cancellationToken);
    }

    /// <inheritdoc />
    public async Task DeleteAsync(Guid id, CancellationToken cancellationToken = default)
    {
        if (!_authorizationContext.CanDelete)
        {
            throw new ForbiddenException("The current caller may not delete event programs.");
        }

        var program = await _repository.GetByIdAsync(id, cancellationToken)
            ?? throw new NotFoundException(nameof(EventProgram), id);

        await _repository.DeleteAsync(program, cancellationToken);
    }
}
