using EntraSample.Events.Domain.Entities;
using EntraSample.Events.Domain.Enums;
using EntraSample.Events.Services.Models;

namespace EntraSample.Events.Services.Interfaces;

/// <summary>
/// Services layer: the business operations for the event programs catalogue. Controllers
/// depend on this interface only (Constitution Article IV); every mutation consults the
/// authorization context before touching the repository (Article VIII).
/// </summary>
public interface IEventProgramService
{
    /// <summary>
    /// Returns one page of the catalogue, ordered by start date descending (FR-005), optionally
    /// filtered by status (FR-006) and by a case-insensitive free-text match on title or
    /// location (FR-007). Page and page size are clamped to safe bounds; a page beyond the
    /// last yields an empty list.
    /// </summary>
    /// <param name="status">When set, only programs with exactly this status are returned.</param>
    /// <param name="search">When set, only programs whose title or location contains this text is returned.</param>
    /// <param name="page">The requested 1-based page number.</param>
    /// <param name="pageSize">The requested page size (default 20, capped at 100).</param>
    /// <param name="cancellationToken">Cancels the operation.</param>
    Task<PagedResult<EventProgram>> SearchAsync(
        EventProgramStatus? status,
        string? search,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default);

    /// <summary>Returns the program with the given identifier (FR-008).</summary>
    /// <param name="id">The program's identifier.</param>
    /// <param name="cancellationToken">Cancels the operation.</param>
    /// <exception cref="Domain.Exceptions.NotFoundException">No program has that identifier.</exception>
    Task<EventProgram> GetByIdAsync(Guid id, CancellationToken cancellationToken = default);

    /// <summary>Creates a new draft program (FR-001..FR-003).</summary>
    /// <param name="title">The display title.</param>
    /// <param name="description">An optional longer description.</param>
    /// <param name="location">Where the program takes place.</param>
    /// <param name="capacity">How many attendees the program can hold.</param>
    /// <param name="startsAt">When the program starts.</param>
    /// <param name="endsAt">When the program ends.</param>
    /// <param name="cancellationToken">Cancels the operation.</param>
    /// <exception cref="Domain.Exceptions.ForbiddenException">The caller may not create programs.</exception>
    /// <exception cref="Domain.Exceptions.DomainException">One or more fields violate an invariant.</exception>
    Task<EventProgram> CreateAsync(
        string title,
        string? description,
        string location,
        int capacity,
        DateTimeOffset startsAt,
        DateTimeOffset endsAt,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Replaces the editable details of a program that is not cancelled (FR-009). A start date
    /// in the past is permitted on update (FR-015 applies at creation only).
    /// </summary>
    /// <param name="id">The program's identifier.</param>
    /// <param name="title">The new display title.</param>
    /// <param name="description">The new optional description.</param>
    /// <param name="location">The new location.</param>
    /// <param name="capacity">The new capacity.</param>
    /// <param name="startsAt">The new start date.</param>
    /// <param name="endsAt">The new end date.</param>
    /// <param name="cancellationToken">Cancels the operation.</param>
    /// <exception cref="Domain.Exceptions.ForbiddenException">The caller may not edit programs.</exception>
    /// <exception cref="Domain.Exceptions.NotFoundException">No program has that identifier.</exception>
    /// <exception cref="Domain.Exceptions.ConflictException">The program is cancelled and therefore read-only.</exception>
    /// <exception cref="Domain.Exceptions.DomainException">One or more fields violate an invariant.</exception>
    Task UpdateAsync(
        Guid id,
        string title,
        string? description,
        string location,
        int capacity,
        DateTimeOffset startsAt,
        DateTimeOffset endsAt,
        CancellationToken cancellationToken = default);

    /// <summary>Transitions a draft program to published (FR-010).</summary>
    /// <param name="id">The program's identifier.</param>
    /// <param name="cancellationToken">Cancels the operation.</param>
    /// <exception cref="Domain.Exceptions.ForbiddenException">The caller may not publish programs.</exception>
    /// <exception cref="Domain.Exceptions.NotFoundException">No program has that identifier.</exception>
    /// <exception cref="Domain.Exceptions.ConflictException">The program is not a draft (FR-012).</exception>
    Task PublishAsync(Guid id, CancellationToken cancellationToken = default);

    /// <summary>
    /// Transitions a draft or published program to cancelled (FR-011). The program remains
    /// visible in the catalogue but becomes read-only.
    /// </summary>
    /// <param name="id">The program's identifier.</param>
    /// <param name="cancellationToken">Cancels the operation.</param>
    /// <exception cref="Domain.Exceptions.ForbiddenException">The caller may not edit programs.</exception>
    /// <exception cref="Domain.Exceptions.NotFoundException">No program has that identifier.</exception>
    /// <exception cref="Domain.Exceptions.ConflictException">The program is already cancelled (FR-012).</exception>
    Task CancelAsync(Guid id, CancellationToken cancellationToken = default);

    /// <summary>Permanently removes a program of any status (FR-013, hard delete).</summary>
    /// <param name="id">The program's identifier.</param>
    /// <param name="cancellationToken">Cancels the operation.</param>
    /// <exception cref="Domain.Exceptions.ForbiddenException">The caller may not delete programs.</exception>
    /// <exception cref="Domain.Exceptions.NotFoundException">No program has that identifier.</exception>
    Task DeleteAsync(Guid id, CancellationToken cancellationToken = default);
}
