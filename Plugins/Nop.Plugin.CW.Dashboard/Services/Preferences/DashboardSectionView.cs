using Nop.Plugin.CW.Dashboard.Domain;

namespace Nop.Plugin.CW.Dashboard.Services.Preferences;

/// <summary>
/// How a section is drawn for one user: the store's rule with the user's last choice applied.
/// </summary>
/// <param name="Hidden">Not drawn at all</param>
/// <param name="Collapsed">Drawn collapsed</param>
/// <param name="CanCollapse">Has the collapse / expand control</param>
/// <param name="CanHide">Has the hide control</param>
public record DashboardSectionView(bool Hidden, bool Collapsed, bool CanCollapse, bool CanHide)
{
    /// <summary>
    /// Applies a user's choice to the store's rule. The rule decides what the user may do: an
    /// <see cref="DashboardSectionState.AlwaysShow"/> section ignores every choice; only a
    /// <see cref="DashboardSectionState.UserMayHide"/> section can be hidden. A choice the rule no longer allows
    /// (the store changed the rule since) is ignored, not deleted, so it applies again if the rule allows it again.
    /// </summary>
    /// <param name="rule">The store's rule for the section</param>
    /// <param name="choice">The user's last choice; null when they made none</param>
    public static DashboardSectionView Resolve(DashboardSectionState rule, DashboardUserSectionState? choice)
    {
        if (rule == DashboardSectionState.AlwaysShow)
            return new DashboardSectionView(false, false, false, false);

        var canHide = rule == DashboardSectionState.UserMayHide;
        if (canHide && choice == DashboardUserSectionState.Hidden)
            return new DashboardSectionView(true, false, true, true);

        var collapsed = choice switch
        {
            DashboardUserSectionState.Collapsed => true,
            DashboardUserSectionState.Expanded => false,
            _ => rule == DashboardSectionState.Collapse
        };

        return new DashboardSectionView(false, collapsed, true, canHide);
    }
}
