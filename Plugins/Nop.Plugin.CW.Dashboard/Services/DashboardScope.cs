namespace Nop.Plugin.CW.Dashboard.Services;

/// <summary>
/// The store whose figures the current user may see, and whether they may pick another.
/// </summary>
/// <param name="StoreId">The store; 0 when the user has no store to see</param>
/// <param name="CanPickStore">Whether the user may pick any store</param>
public record DashboardScope(int StoreId, bool CanPickStore)
{
    /// <summary>
    /// The scope of a user who has no store to see.
    /// </summary>
    public static DashboardScope None { get; } = new(0, false);

    /// <summary>
    /// Whether there is a store to show.
    /// </summary>
    public bool HasStore => StoreId > 0;
}
