using EntraSample.Events.Contracts;

namespace EntraSample.Events.Client;

/// <summary>
/// Client layer: the seam between the web application and the Event Programs API — the web
/// app's only route to data (Constitution Article I addendum), and the analogue of Phase 1's
/// repository interfaces (Article III). Every method returns a discriminated
/// <see cref="ApiResult"/>; no HTTP type, status code, or raw payload crosses this boundary
/// (FR-116), and expected failures (400/404/409) are return values, never exceptions.
/// </summary>
public interface IEventProgramApiClient
{
    /// <summary>Browses the catalogue with the given filter, search, and page (FR-101..FR-105).</summary>
    /// <param name="query">The coordinator's current catalogue view.</param>
    /// <param name="cancellationToken">Cancels the operation; caller aborts propagate.</param>
    Task<ApiResult<PagedResponse<EventProgramResponse>>> SearchAsync(
        CatalogueQuery query,
        CancellationToken cancellationToken);

    /// <summary>Returns a single program by its identifier (FR-106).</summary>
    /// <param name="id">The program's identifier.</param>
    /// <param name="cancellationToken">Cancels the operation; caller aborts propagate.</param>
    Task<ApiResult<EventProgramResponse>> GetByIdAsync(Guid id, CancellationToken cancellationToken);

    /// <summary>Creates a program; it is recorded as a draft (FR-107).</summary>
    /// <param name="request">The program's details.</param>
    /// <param name="cancellationToken">Cancels the operation; caller aborts propagate.</param>
    Task<ApiResult<EventProgramResponse>> CreateAsync(
        CreateEventProgramRequest request,
        CancellationToken cancellationToken);

    /// <summary>Replaces the editable details of a program that is not cancelled (FR-108).</summary>
    /// <param name="id">The program's identifier.</param>
    /// <param name="request">The program's new details.</param>
    /// <param name="cancellationToken">Cancels the operation; caller aborts propagate.</param>
    Task<ApiResult> UpdateAsync(
        Guid id,
        UpdateEventProgramRequest request,
        CancellationToken cancellationToken);

    /// <summary>Transitions a draft program to published (FR-109).</summary>
    /// <param name="id">The program's identifier.</param>
    /// <param name="cancellationToken">Cancels the operation; caller aborts propagate.</param>
    Task<ApiResult> PublishAsync(Guid id, CancellationToken cancellationToken);

    /// <summary>Transitions a draft or published program to cancelled (FR-109).</summary>
    /// <param name="id">The program's identifier.</param>
    /// <param name="cancellationToken">Cancels the operation; caller aborts propagate.</param>
    Task<ApiResult> CancelAsync(Guid id, CancellationToken cancellationToken);

    /// <summary>Permanently removes a program of any status (FR-109). Not reversible.</summary>
    /// <param name="id">The program's identifier.</param>
    /// <param name="cancellationToken">Cancels the operation; caller aborts propagate.</param>
    Task<ApiResult> DeleteAsync(Guid id, CancellationToken cancellationToken);
}
