using System.Reflection;
using System.Runtime.CompilerServices;
using AwesomeAssertions;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Abstractions;
using Microsoft.AspNetCore.Mvc.Razor;
using Microsoft.AspNetCore.Routing;
using NUnit.Framework;

namespace CW.Tests;

/// <summary>
/// Which of nop's storefront views the CW plugins replace. nop asks for its views by name, so a plugin that puts its own
/// folder ahead of nop's replaces every nop view that happens to have the name of one of its files, on every page and
/// without a word: the page then fails, or shows something else.
/// </summary>
[TestFixture]
public class PluginViewsTests
{
    /// <summary>
    /// The views replaced on purpose
    /// </summary>
    private static readonly string[] Replaced =
    [
        "CW.Core: Customer/Register",
        "CW.Core: Order/Details",
        "CW.Core: ReturnRequest/CustomerReturnRequests",
        "CW.Core: ReturnRequest/ReturnRequest",
        "CW.Core: Shared/Components/FlyoutShoppingCart/Default",
        "CW.Core: Shared/Components/OrderTotals/Default"
    ];

    private static string Root([CallerFilePath] string path = "") => Path.GetFullPath(Path.Combine(Path.GetDirectoryName(path)!, "..", ".."));

    private static IEnumerable<IViewLocationExpander> Expanders() =>
        Directory.GetFiles(TestContext.CurrentContext.TestDirectory, "Nop.Plugin.*.dll")
            .SelectMany(file => Assembly.LoadFrom(file).GetTypes())
            .Where(type => typeof(IViewLocationExpander).IsAssignableFrom(type) && type is { IsClass: true, IsAbstract: false })
            .Select(type => (IViewLocationExpander)Activator.CreateInstance(type)!);

    /// <summary>
    /// nop's storefront views as it asks for them: the controller's folder and the name. A shared view is asked for with
    /// the folder of whichever controller draws the page.
    /// </summary>
    private static IEnumerable<(string Folder, string Name)> NopViews()
    {
        var views = Path.Combine(Root(), "Presentation", "Nop.Web", "Views");

        return Directory.GetFiles(views, "*.cshtml", SearchOption.AllDirectories)
            .Select(file => Path.GetRelativePath(views, file).Replace('\\', '/')[..^".cshtml".Length].Split('/', 2))
            .Where(parts => parts.Length == 2 && !parts[1].EndsWith("_ViewImports"))
            .Select(parts => (parts[0], parts[1]));
    }

    [Test]
    public void A_plugin_replaces_only_the_storefront_views_it_means_to()
    {
        var nopViews = NopViews().ToList();
        var folders = nopViews.Select(view => view.Folder).Distinct().ToArray();
        var expanders = Expanders().ToList();
        var found = new SortedSet<string>(StringComparer.Ordinal);

        nopViews.Should().Contain(("Checkout", "PaymentInfo"));
        expanders.Should().NotBeEmpty();

        foreach (var expander in expanders)
        foreach (var (folder, name) in nopViews)
        foreach (var controller in folder == "Shared" ? folders : [folder])
        {
            var context = new ViewLocationExpanderContext(
                new ActionContext(new DefaultHttpContext(), new RouteData(), new ActionDescriptor()), name, controller, null, null, false)
            {
                Values = new Dictionary<string, string?>()
            };
            expander.PopulateValues(context);

            foreach (var location in expander.ExpandViewLocations(context, []))
            {
                var path = string.Format(location, name, controller, string.Empty).TrimStart('~', '/');

                if (path.StartsWith("Plugins/") && File.Exists(Path.Combine(Root(), "Plugins", "Nop.Plugin." + path["Plugins/".Length..])))
                    found.Add($"{path.Split('/')[1]}: {folder}/{name}");
            }
        }

        found.Except(Replaced).Should().BeEmpty("nop asks for these views by name and would get the plugin's");
        Replaced.Except(found).Should().BeEmpty("each of these takes the place of a nop view");
    }
}
