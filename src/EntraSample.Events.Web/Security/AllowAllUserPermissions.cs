namespace EntraSample.Events.Web.Security;

/// <summary>
/// Web layer: the Phase 2 permissive default — everyone may do everything, and the display
/// name is a placeholder (Constitution Article VIII: named seams, permissive defaults). Phase 3
/// replaces this registration in <c>WebModule</c> with a claims-backed implementation; nothing
/// else changes.
/// </summary>
public sealed class AllowAllUserPermissions : IUserPermissions
{
    /// <inheritdoc />
    public bool CanEdit => true;

    /// <inheritdoc />
    public bool CanPublish => true;

    /// <inheritdoc />
    public bool CanDelete => true;

    /// <inheritdoc />
    public string DisplayName => "Guest";
}
