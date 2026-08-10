namespace EntraSample.Events.Web.Security;

/// <summary>
/// Web layer: the per-user gating seam (Constitution Article VIII). Views consult it as a
/// clause separate from status gating — status rules are real in Phase 2 (FR-109), permission
/// rules are inert until Phase 3 swaps <see cref="AllowAllUserPermissions"/> for a
/// claims-backed implementation (research R8). Keeping the clauses apart from the start means
/// Phase 3 changes a registration, not every view.
/// </summary>
public interface IUserPermissions
{
    /// <summary>Whether the current user may edit programs.</summary>
    bool CanEdit { get; }

    /// <summary>Whether the current user may publish or cancel programs.</summary>
    bool CanPublish { get; }

    /// <summary>Whether the current user may delete programs.</summary>
    bool CanDelete { get; }

    /// <summary>The name the navigation region shows for the current user (FR-120).</summary>
    string DisplayName { get; }
}
