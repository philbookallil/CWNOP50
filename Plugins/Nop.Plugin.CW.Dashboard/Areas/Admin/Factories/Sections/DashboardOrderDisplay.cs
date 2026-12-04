using Nop.Core.Domain.Orders;
using Nop.Plugin.CW.Dashboard.Services.Queries;

namespace Nop.Plugin.CW.Dashboard.Areas.Admin.Factories.Sections;

/// <summary>
/// How an order reads on the dashboard and in its reports: who it is for, where it went, the colour of its status.
/// </summary>
public static class DashboardOrderDisplay
{
    /// <summary>
    /// The packname (with "+N" for the others on the order), else the customer who placed it.
    /// </summary>
    public static string For(DashboardOrderRow order) =>
        order.PackName == null ? order.CustomerName : WithOthers(order.PackName, order.PackNameCount);

    /// <summary>
    /// The site of the order's lines in scope (with "+N" for the others); empty when none has one.
    /// </summary>
    public static string Site(DashboardOrderRow order) =>
        order.Branch == null ? string.Empty : WithOthers(order.Branch, order.BranchCount);

    /// <summary>
    /// The badge colour of an order status: pending waits (warning), processing is under way (info), complete is
    /// done (success), cancelled (danger). The badge always carries the status name too.
    /// </summary>
    public static string StatusClass(OrderStatus status) => status switch
    {
        OrderStatus.Pending => "warning",
        OrderStatus.Processing => "info",
        OrderStatus.Complete => "success",
        _ => "danger"
    };

    /// <summary>
    /// A name with "+N" for the others of its kind on the order.
    /// </summary>
    public static string WithOthers(string name, int count) =>
        count > 1 ? $"{name} +{count - 1}" : name;
}
