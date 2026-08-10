using EntraSample.Events.Api.Mapping;
using EntraSample.Events.Contracts;
using EntraSample.Events.Domain.Enums;
using EntraSample.Events.Services.Interfaces;
using Microsoft.AspNetCore.Mvc;

namespace EntraSample.Events.Api.Controllers;

/// <summary>
/// Api layer: the HTTP surface of the event programs catalogue. Depends on
/// <see cref="IEventProgramService"/> only (Constitution Article IV); accepts and returns DTOs
/// exclusively (Article VII). Error responses are produced by the ProblemDetails middleware.
/// </summary>
[ApiController]
[Route("api/event-programs")]
[Produces("application/json")]
public class EventProgramsController : ControllerBase
{
    private readonly IEventProgramService _service;

    /// <summary>Creates the controller.</summary>
    /// <param name="service">The event programs business service.</param>
    public EventProgramsController(IEventProgramService service)
    {
        _service = service;
    }

    /// <summary>
    /// Browses the catalogue, ordered by start date descending, in pages — optionally filtered
    /// by status and by a case-insensitive free-text match on title or location.
    /// </summary>
    /// <param name="request">The query parameters: status, search, page, and page size.</param>
    /// <param name="cancellationToken">Cancels the operation.</param>
    [HttpGet]
    [ProducesResponseType<PagedResponse<EventProgramResponse>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<PagedResponse<EventProgramResponse>>> List(
        [FromQuery] ListEventProgramsRequest request,
        CancellationToken cancellationToken = default)
    {
        // Safe after validation: the validator has already refused unrecognised values.
        EventProgramStatus? status = request.Status is null
            ? null
            : Enum.Parse<EventProgramStatus>(request.Status, ignoreCase: true);

        var result = await _service.SearchAsync(
            status, request.Search, request.Page, request.PageSize, cancellationToken);

        return Ok(new PagedResponse<EventProgramResponse>(
            result.Items.Select(EventProgramResponseMapper.ToResponse).ToList(),
            result.Page,
            result.PageSize,
            result.TotalCount,
            result.TotalPages));
    }

    /// <summary>Returns a single program by its identifier.</summary>
    /// <param name="id">The program's identifier.</param>
    /// <param name="cancellationToken">Cancels the operation.</param>
    [HttpGet("{id:guid}")]
    [ProducesResponseType<EventProgramResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<EventProgramResponse>> GetById(
        Guid id,
        CancellationToken cancellationToken = default)
    {
        var program = await _service.GetByIdAsync(id, cancellationToken);

        return Ok(EventProgramResponseMapper.ToResponse(program));
    }

    /// <summary>Creates a program. It is recorded as a draft.</summary>
    /// <param name="request">The program's details.</param>
    /// <param name="cancellationToken">Cancels the operation.</param>
    [HttpPost]
    [ProducesResponseType<EventProgramResponse>(StatusCodes.Status201Created)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<EventProgramResponse>> Create(
        CreateEventProgramRequest request,
        CancellationToken cancellationToken = default)
    {
        var program = await _service.CreateAsync(
            request.Title,
            request.Description,
            request.Location,
            request.Capacity,
            request.StartsAt,
            request.EndsAt,
            cancellationToken);

        return CreatedAtAction(
            nameof(GetById),
            new { id = program.Id },
            EventProgramResponseMapper.ToResponse(program));
    }

    /// <summary>Replaces the editable details of a program that is not cancelled.</summary>
    /// <param name="id">The program's identifier.</param>
    /// <param name="request">The program's new details.</param>
    /// <param name="cancellationToken">Cancels the operation.</param>
    [HttpPut("{id:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Update(
        Guid id,
        UpdateEventProgramRequest request,
        CancellationToken cancellationToken = default)
    {
        await _service.UpdateAsync(
            id,
            request.Title,
            request.Description,
            request.Location,
            request.Capacity,
            request.StartsAt,
            request.EndsAt,
            cancellationToken);

        return NoContent();
    }

    /// <summary>
    /// Transitions a draft program to published. A separate endpoint (not a PATCH on status)
    /// so Phase 3 can gate publishing on its own Entra ID scope without reshaping the API.
    /// </summary>
    /// <param name="id">The program's identifier.</param>
    /// <param name="cancellationToken">Cancels the operation.</param>
    [HttpPost("{id:guid}/publish")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Publish(Guid id, CancellationToken cancellationToken = default)
    {
        await _service.PublishAsync(id, cancellationToken);

        return NoContent();
    }

    /// <summary>
    /// Transitions a draft or published program to cancelled. The program remains visible in
    /// the catalogue but becomes read-only.
    /// </summary>
    /// <param name="id">The program's identifier.</param>
    /// <param name="cancellationToken">Cancels the operation.</param>
    [HttpPost("{id:guid}/cancel")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Cancel(Guid id, CancellationToken cancellationToken = default)
    {
        await _service.CancelAsync(id, cancellationToken);

        return NoContent();
    }

    /// <summary>Permanently removes a program of any status. Deletion is not reversible.</summary>
    /// <param name="id">The program's identifier.</param>
    /// <param name="cancellationToken">Cancels the operation.</param>
    [HttpDelete("{id:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Delete(Guid id, CancellationToken cancellationToken = default)
    {
        await _service.DeleteAsync(id, cancellationToken);

        return NoContent();
    }
}
