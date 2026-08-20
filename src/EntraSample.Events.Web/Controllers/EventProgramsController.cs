using EntraSample.Events.Client;
using EntraSample.Events.Contracts;
using EntraSample.Events.Web.Infrastructure;
using EntraSample.Events.Web.Models;
using EntraSample.Events.Web.Security;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Identity.Web;

namespace EntraSample.Events.Web.Controllers;

/// <summary>
/// Web layer: the coordinator's pages over the Event Programs API. Depends on
/// <see cref="IEventProgramApiClient"/> only (Constitution Article IV analogue) — no
/// HttpClient, handler, or HTTP type appears here. Every action is a total switch over the
/// <see cref="ApiResult"/> outcomes, because the API's failure modes are expected traffic
/// (research R6). <see cref="Index"/> and <see cref="Details"/> stay anonymous-reachable
/// (FR-004); every write action requires sign-in. The controller-level
/// <see cref="AuthorizeForScopesAttribute"/> re-challenges on missing consent or session expiry
/// instead of throwing (FR-009, research.md R3).
/// </summary>
[AuthorizeForScopes(ScopeKeySection = "EventProgramsApi:ScopesForConsent")]
public class EventProgramsController : Controller
{
    private readonly IEventProgramApiClient _client;
    private readonly IUserPermissions _permissions;

    /// <summary>Creates the controller.</summary>
    /// <param name="client">The typed client — the web app's only route to data.</param>
    /// <param name="permissions">The per-user gating seam; claims-backed as of Phase 3b.</param>
    public EventProgramsController(IEventProgramApiClient client, IUserPermissions permissions)
    {
        _client = client;
        _permissions = permissions;
    }

    /// <summary>
    /// The catalogue: list, page, filter, and search, all bound from — and re-emitted into —
    /// the address bar so any view can be bookmarked or shared (FR-101..FR-105).
    /// </summary>
    /// <param name="status">The status filter as typed in the address; unrecognised → all.</param>
    /// <param name="search">The search term matching title or location.</param>
    /// <param name="page">The 1-based page number.</param>
    /// <param name="pageSize">The page size; honoured from shared addresses, no UI control.</param>
    /// <param name="cancellationToken">Cancels the operation.</param>
    [AllowAnonymous]
    [HttpGet("/")]
    [HttpGet("/event-programs")]
    public async Task<IActionResult> Index(
        string? status,
        string? search,
        int? page,
        int? pageSize,
        CancellationToken cancellationToken = default)
    {
        var query = CatalogueQueryParser.Parse(status, search, page, pageSize);
        var result = await _client.SearchAsync(query, cancellationToken);

        if (result is { IsSuccess: true })
        {
            return View(new EventProgramListViewModel(result.Value!, query));
        }

        // The catalogue has no input to reject and nothing to be forbidden from or conflict
        // with in this phase; every non-success outcome is the API being unusable (FR-115).
        Response.StatusCode = StatusCodes.Status503ServiceUnavailable;
        return View("ServiceUnavailable");
    }

    /// <summary>The empty create form (FR-107).</summary>
    [Authorize]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    [HttpGet("/event-programs/create")]
    public IActionResult Create()
    {
        return View(new EventProgramFormViewModel());
    }

    /// <summary>
    /// Creates the program (FR-107): a plain form POST (FR-121, anti-forgery per FR-117),
    /// then 303 to the catalogue with a confirmation naming the program (FR-114), or the form
    /// redisplayed with the API's messages anchored to their fields and every value preserved
    /// (FR-111, FR-112). A 403 redisplays the same form with a permission message, input intact
    /// (FR-317).
    /// </summary>
    /// <param name="form">The submitted form values.</param>
    /// <param name="cancellationToken">Cancels the operation.</param>
    [Authorize]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    [HttpPost("/event-programs/create")]
    public async Task<IActionResult> Create(
        EventProgramFormViewModel form,
        CancellationToken cancellationToken = default)
    {
        // The annotations mirror the API's rules (FR-111), so an obviously incomplete form
        // never leaves the web app; the API stays the authority on everything subtler.
        if (!ModelState.IsValid)
        {
            return View(form);
        }

        var result = await _client.CreateAsync(form.ToCreateRequest(), cancellationToken);
        return result.ToActionResult(
            this,
            onSuccess: () => this.SeeOther(nameof(Index))
                .WithSuccess($"Program \"{result.Value!.Title}\" was created."),
            onValidationFailure: () => View(form),
            onForbidden: () =>
            {
                ModelState.AddModelError(string.Empty, "Your account does not have permission to create programs.");
                return View(form);
            });
    }

    /// <summary>
    /// One program's full details, offering only the actions legal for its current status —
    /// a cancelled program shows delete alone, never present-but-failing buttons (FR-106, FR-109).
    /// </summary>
    /// <param name="id">The program's identifier; a non-identifier address never reaches here.</param>
    /// <param name="cancellationToken">Cancels the operation.</param>
    [AllowAnonymous]
    [HttpGet("/event-programs/{id:guid}")]
    public async Task<IActionResult> Details(Guid id, CancellationToken cancellationToken = default)
    {
        var result = await _client.GetByIdAsync(id, cancellationToken);

        if (result is { IsSuccess: true })
        {
            return View(new EventProgramDetailsViewModel(result.Value!, _permissions));
        }

        if (result is { IsNotFound: true })
        {
            // A deleted or mistyped program is an expected dead end: an actionable page with a
            // way back to the catalogue, not a blank framework response (FR-115).
            Response.StatusCode = StatusCodes.Status404NotFound;
            return View("NotFound");
        }

        // A GET has no input to reject and nothing to conflict with; the remaining outcomes all
        // mean the API is unusable right now (FR-115).
        Response.StatusCode = StatusCodes.Status503ServiceUnavailable;
        return View("ServiceUnavailable");
    }

    /// <summary>
    /// The edit form, pre-populated (FR-108). A cancelled program never gets a form — the route
    /// itself answers with a redirect to the details page and a warning, mirroring the details
    /// page not offering the action in the first place (FR-109).
    /// </summary>
    /// <param name="id">The program's identifier.</param>
    /// <param name="cancellationToken">Cancels the operation.</param>
    [Authorize]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    [HttpGet("/event-programs/{id:guid}/edit")]
    public async Task<IActionResult> Edit(Guid id, CancellationToken cancellationToken = default)
    {
        var result = await _client.GetByIdAsync(id, cancellationToken);
        return result.ToActionResult(
            this,
            onSuccess: () => result.Value!.Status is EventProgramStatusDto.Cancelled
                ? this.SeeOther(nameof(Details), new { id })
                    .WithWarning("A cancelled program cannot be edited.")
                : View(EventProgramFormViewModel.FromResponse(result.Value)));
    }

    /// <summary>
    /// Replaces the program's editable details (FR-108): 303 to the catalogue with a
    /// confirmation, the form redisplayed with field-anchored messages (FR-112), the not-found
    /// page, or — when the program's status changed under the coordinator — 303 to the details
    /// page carrying the API's plain-language explanation (FR-113).
    /// </summary>
    /// <param name="id">The program's identifier.</param>
    /// <param name="form">The submitted form values.</param>
    /// <param name="cancellationToken">Cancels the operation.</param>
    [Authorize]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    [HttpPost("/event-programs/{id:guid}/edit")]
    public async Task<IActionResult> Edit(
        Guid id,
        EventProgramFormViewModel form,
        CancellationToken cancellationToken = default)
    {
        if (!ModelState.IsValid)
        {
            return View(form);
        }

        var result = await _client.UpdateAsync(id, form.ToUpdateRequest(), cancellationToken);
        return result.ToActionResult(
            this,
            onSuccess: () => this.SeeOther(nameof(Index))
                .WithSuccess($"Program \"{form.Title}\" was updated."),
            onValidationFailure: () => View(form),
            onConflict: message => this.SeeOther(nameof(Details), new { id }).WithWarning(message),
            onForbidden: () =>
            {
                ModelState.AddModelError(string.Empty, "Your account does not have permission to edit this program.");
                return View(form);
            });
    }

    /// <summary>
    /// Publishes a draft (FR-109): a direct POST from the details page — publishing is
    /// reversible in spirit (cancel exists), so it needs no confirmation page (FR-110 names
    /// only cancel and delete). A 409 means someone else moved the program first; the API's
    /// explanation lands on the details page as plain language (FR-113).
    /// </summary>
    /// <param name="id">The program's identifier.</param>
    /// <param name="cancellationToken">Cancels the operation.</param>
    [Authorize]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    [HttpPost("/event-programs/{id:guid}/publish")]
    public async Task<IActionResult> Publish(Guid id, CancellationToken cancellationToken = default)
    {
        var result = await _client.PublishAsync(id, cancellationToken);
        return result.ToActionResult(
            this,
            onSuccess: () => this.SeeOther(nameof(Details), new { id })
                .WithSuccess("The program is now published."),
            onConflict: message => this.SeeOther(nameof(Details), new { id }).WithWarning(message),
            onForbidden: () => this.SeeOther(nameof(Details), new { id })
                .WithWarning("Your account does not have permission to publish this program."));
    }

    /// <summary>
    /// The cancel confirmation page (FR-110): a dedicated server-rendered page, not a script
    /// dialog, because the flow must work with JavaScript disabled (FR-121). Nothing changes
    /// until the page's form POSTs to <see cref="CancelConfirmed"/>.
    /// </summary>
    /// <param name="id">The program's identifier.</param>
    /// <param name="cancellationToken">Cancels the operation.</param>
    [Authorize]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    [HttpGet("/event-programs/{id:guid}/cancel")]
    public async Task<IActionResult> Cancel(Guid id, CancellationToken cancellationToken = default)
    {
        var result = await _client.GetByIdAsync(id, cancellationToken);
        return result.ToActionResult(this, onSuccess: () => View(result.Value));
    }

    /// <summary>
    /// Cancels the program after explicit confirmation (FR-109, FR-110). The API referees the
    /// transition: a 409 lands back on the details page with its explanation (FR-113).
    /// </summary>
    /// <param name="id">The program's identifier.</param>
    /// <param name="cancellationToken">Cancels the operation.</param>
    [Authorize]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    [HttpPost("/event-programs/{id:guid}/cancel")]
    public async Task<IActionResult> CancelConfirmed(Guid id, CancellationToken cancellationToken = default)
    {
        var result = await _client.CancelAsync(id, cancellationToken);
        return result.ToActionResult(
            this,
            onSuccess: () => this.SeeOther(nameof(Details), new { id })
                .WithSuccess("The program is now cancelled."),
            onConflict: message => this.SeeOther(nameof(Details), new { id }).WithWarning(message),
            onForbidden: () => this.SeeOther(nameof(Details), new { id })
                .WithWarning("Your account does not have permission to cancel this program."));
    }

    /// <summary>
    /// The delete confirmation page (FR-110): dedicated and server-rendered, like cancel's
    /// (FR-121). Nothing changes until the page's form POSTs to <see cref="DeleteConfirmed"/>.
    /// </summary>
    /// <param name="id">The program's identifier.</param>
    /// <param name="cancellationToken">Cancels the operation.</param>
    [Authorize]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    [HttpGet("/event-programs/{id:guid}/delete")]
    public async Task<IActionResult> Delete(Guid id, CancellationToken cancellationToken = default)
    {
        var result = await _client.GetByIdAsync(id, cancellationToken);
        return result.ToActionResult(this, onSuccess: () => View(result.Value));
    }

    /// <summary>
    /// Permanently removes the program after explicit confirmation (FR-109, FR-110), landing on
    /// the catalogue with the removal confirmed (FR-114). A 404 means it was already gone —
    /// which is the outcome the coordinator wanted, so it is a warning on the catalogue, not an
    /// error page (spec edge case).
    /// </summary>
    /// <param name="id">The program's identifier.</param>
    /// <param name="cancellationToken">Cancels the operation.</param>
    [Authorize]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    [HttpPost("/event-programs/{id:guid}/delete")]
    public async Task<IActionResult> DeleteConfirmed(Guid id, CancellationToken cancellationToken = default)
    {
        var result = await _client.DeleteAsync(id, cancellationToken);
        return result.ToActionResult(
            this,
            onSuccess: () => this.SeeOther(nameof(Index)).WithSuccess("The program was deleted."),
            onNotFound: () => this.SeeOther(nameof(Index))
                .WithWarning("The program had already been removed."),
            onForbidden: () => this.SeeOther(nameof(Index))
                .WithWarning("Your account does not have permission to delete this program."));
    }
}
