using Microsoft.AspNetCore.Mvc.Razor;
using Microsoft.Extensions.DependencyInjection;
using Nop.Plugin.CW.Core.Services.Orders;

namespace Nop.Plugin.CW.Core.Infrastructure;

/// <summary>
/// Puts CW.Core's view locations (<see cref="ViewsPathsRegistry"/>) ahead of every other location, the theme's and nop's
/// included, on the storefront and in the admin area alike
/// </summary>
/// <remarks>
/// nop asks for its views by name, so a CW view with the same name at one of these locations is the one that renders,
/// and a theme cannot replace it: the theme's locations come after CW's. The views of <see cref="BranchDeliveryLocation"/>
/// replace nop's only in a checkout whose order goes to the customer's branch.
/// </remarks>
public class ViewLocationExpander : IViewLocationExpander
{
    private const string BranchDeliveryKey = "cw.branchdelivery";

    /// <summary>
    /// The delivery step of a checkout whose order goes only to the customer's branch
    /// </summary>
    public const string BranchDeliveryLocation = "~/Plugins/CW.Core/Views/BranchDelivery/{0}.cshtml";

    /// <summary>
    /// Adds the one thing the locations depend on to the lookup's cache key: whether this request is a checkout whose
    /// order goes only to the customer's branch
    /// </summary>
    /// <param name="context">View location expander context</param>
    public void PopulateValues(ViewLocationExpanderContext context)
    {
        if (context.ActionContext.HttpContext.RequestServices?.GetService<BranchDeliveryContext>()?.Delivery != null)
            context.Values[BranchDeliveryKey] = bool.TrueString;
    }

    /// <summary>
    /// CW.Core's locations first, then every location already registered that is not one of them
    /// </summary>
    /// <param name="context">View location expander context</param>
    /// <param name="viewLocations">The locations registered before this expander runs</param>
    /// <returns>The locations in the order they are searched</returns>
    public IEnumerable<string> ExpandViewLocations(ViewLocationExpanderContext context, IEnumerable<string> viewLocations)
    {
        var locations = ViewsPathsRegistry.ViewsPaths.Concat(viewLocations.Where(location => !ViewsPathsRegistry.ViewsPaths.Contains(location)));

        return context.Values?.ContainsKey(BranchDeliveryKey) == true ? locations.Prepend(BranchDeliveryLocation) : locations;
    }
}