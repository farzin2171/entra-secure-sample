using EntraSample.Events.Contracts;
using EntraSample.Events.Web.Security;

namespace EntraSample.Events.Web.Models;

/// <summary>
/// Web layer: one program's details plus the exact action set legal for it (FR-106, FR-109).
/// Each flag combines two deliberately separate clauses — the status rule (real in Phase 2,
/// data-model.md §3 legality table) and the per-user permission (always true until Phase 3) —
/// so views render <c>Model.CanX</c> and never re-derive lifecycle rules inline (research R8).
/// </summary>
public sealed class EventProgramDetailsViewModel
{
    /// <summary>Builds the view model, computing action legality from status and permissions.</summary>
    /// <param name="program">The program as the API returned it.</param>
    /// <param name="permissions">The per-user gating seam; permissive until Phase 3.</param>
    public EventProgramDetailsViewModel(EventProgramResponse program, IUserPermissions permissions)
    {
        Program = program;

        // Status clause first (FR-109), permission clause second (the Phase 3 seam) — kept
        // separate so Phase 3 changes a registration, never these rules.
        CanEdit = program.Status is EventProgramStatusDto.Draft or EventProgramStatusDto.Published
            && permissions.CanEdit;
        CanPublish = program.Status is EventProgramStatusDto.Draft
            && permissions.CanPublish;
        CanCancel = program.Status is EventProgramStatusDto.Published
            && permissions.CanPublish;
        CanDelete = permissions.CanDelete;
    }

    /// <summary>The program as the API returned it.</summary>
    public EventProgramResponse Program { get; }

    /// <summary>Whether edit is offered: draft or published, and the user may edit (FR-108).</summary>
    public bool CanEdit { get; }

    /// <summary>Whether publish is offered: draft only, and the user may publish (FR-109).</summary>
    public bool CanPublish { get; }

    /// <summary>Whether cancel is offered: published only, and the user may publish (FR-109).</summary>
    public bool CanCancel { get; }

    /// <summary>Whether delete is offered: any status, when the user may delete (FR-109).</summary>
    public bool CanDelete { get; }
}
