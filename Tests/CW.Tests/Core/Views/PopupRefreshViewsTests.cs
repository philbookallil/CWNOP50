using System.Text.RegularExpressions;
using System.Xml.Linq;
using AwesomeAssertions;
using NUnit.Framework;

namespace CW.Tests.Core.Views;

/// <summary>
/// A CW admin popup refreshes the page that opened it through the shared _PopupRefresh partial, which hands the ids
/// and names from its link to a script as data. A value from the request or from the ViewBag written into a script
/// runs as code with the administrator's session (the filter on the popup actions only narrows that), so no CW view
/// writes one there
/// </summary>
[TestFixture]
public class PopupRefreshViewsTests
{
    #region Fields

    private const string PARTIAL = "~/Plugins/CW.Core/Areas/Admin/Views/Shared/_PopupRefresh.cshtml";

    /// <summary>
    /// What a view reads the request or the controller's loose values through. A local copy of one written into a
    /// script is not caught: the script itself is the place to look when this list grows
    /// </summary>
    private static readonly string[] _requestValues =
        ["Request.Query", "Request.Form", "Request.RouteValues", "ViewBag.", "ViewData[", "TempData["];

    private static readonly Regex _scriptBlock = new(@"<script\b[^>]*>(?<body>.*?)</script>",
        RegexOptions.Singleline | RegexOptions.IgnoreCase | RegexOptions.Compiled);

    #endregion

    #region Utilities

    /// <summary>The repository root, found from the test run's folder upwards</summary>
    private static string RepositoryRoot()
    {
        var directory = new DirectoryInfo(TestContext.CurrentContext.TestDirectory);
        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "NopCommerce.sln")))
            directory = directory.Parent;

        directory.Should().NotBeNull("the tests run inside the repository");
        return directory!.FullName;
    }

    private static string CorePlugin() => Path.Combine(RepositoryRoot(), "Plugins", "Nop.Plugin.CW.Core");

    private static bool IsBuildOutput(string path) =>
        path.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}")
        || path.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}");

    /// <summary>The views of the CW-owned plugins and of the CW.Standard theme</summary>
    private static IEnumerable<string> CWViews()
    {
        var root = RepositoryRoot();
        var folders = Directory.GetDirectories(Path.Combine(root, "Plugins"), "Nop.Plugin.CW.*")
            .Concat([
                Path.Combine(root, "Plugins", "Nop.Plugin.ExternalAuth.SSO"),
                Path.Combine(root, "Plugins", "Nop.Plugin.Integration.Odoo"),
                Path.Combine(root, "Plugins", "Nop.Plugin.Payments.NABGateway"),
                Path.Combine(root, "Presentation", "Nop.Web", "Themes", "CW.Standard")
            ])
            .Where(Directory.Exists);

        return folders
            .SelectMany(folder => Directory.EnumerateFiles(folder, "*.cshtml", SearchOption.AllDirectories))
            .Where(path => !IsBuildOutput(path));
    }

    /// <summary>
    /// The CW.Core views that close themselves after a save and refresh their opener, relative to the repository
    /// root so the test names read the same on every machine
    /// </summary>
    private static IEnumerable<string> RefreshingPopups()
    {
        var root = RepositoryRoot();
        return Directory.EnumerateFiles(Path.Combine(CorePlugin(), "Areas", "Admin", "Views"), "*.cshtml", SearchOption.AllDirectories)
            .Where(path => File.ReadAllText(path).Contains("ViewBag.RefreshPage == true"))
            .Select(path => Path.GetRelativePath(root, path))
            .OrderBy(path => path, StringComparer.Ordinal);
    }

    #endregion

    #region Tests

    [Test]
    public void NoCWViewWritesARequestOrViewBagValueIntoAScript()
    {
        var root = RepositoryRoot();
        var offenders = CWViews()
            .SelectMany(path => _scriptBlock.Matches(File.ReadAllText(path))
                .SelectMany(script => _requestValues.Where(term => script.Groups["body"].Value.Contains(term)))
                .Select(term => $"{Path.GetRelativePath(root, path)} ({term})"))
            .Distinct()
            .ToList();

        offenders.Should().BeEmpty("a value from the request or the ViewBag reaches a script through a data attribute, " +
            $"never inside it; found in: {string.Join("; ", offenders)}");
    }

    [Test]
    public void TheCWCoreAdminAreaHasRefreshingPopups()
    {
        RefreshingPopups().Should().HaveCount(16, "a new popup that refreshes its opener renders the shared partial too");
    }

    [TestCaseSource(nameof(RefreshingPopups))]
    public void APopupRefreshesItsOpenerThroughTheSharedPartial(string relativePath)
    {
        var view = File.ReadAllText(Path.Combine(RepositoryRoot(), relativePath));

        view.Contains(PARTIAL).Should().BeTrue($"{relativePath} refreshes its opener through {PARTIAL}");
        view.Contains("window.opener").Should().BeFalse($"{relativePath} leaves the opener to admin.popup.refresh.js");
    }

    [Test]
    public void EveryViewScriptAndStylesheetOfCWCoreIsCopiedToTheOutput()
    {
        var plugin = CorePlugin();
        var project = XDocument.Load(Path.Combine(plugin, "Nop.Plugin.CW.Core.csproj"));
        var copied = project.Descendants()
            .Where(element => element.Name.LocalName is "None" or "Content"
                && element.Elements().Any(child => child.Name.LocalName == "CopyToOutputDirectory"))
            .Select(element => (string)element.Attribute("Update") ?? (string)element.Attribute("Include"))
            .Where(item => item is not null)
            .Select(item => item!.Replace('\\', Path.DirectorySeparatorChar))
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        var missing = new[] { "Areas", "Views", "Content", "lib" }
            .Select(folder => Path.Combine(plugin, folder))
            .Where(Directory.Exists)
            .SelectMany(folder => Directory.EnumerateFiles(folder, "*.*", SearchOption.AllDirectories))
            .Where(path => path.EndsWith(".cshtml", StringComparison.OrdinalIgnoreCase)
                || path.EndsWith(".js", StringComparison.OrdinalIgnoreCase)
                || path.EndsWith(".css", StringComparison.OrdinalIgnoreCase))
            .Select(path => Path.GetRelativePath(plugin, path))
            .Where(path => !copied.Contains(path))
            .ToList();

        missing.Should().BeEmpty("a file without its entry is not deployed, and the page asks for it in vain; " +
            $"missing: {string.Join("; ", missing)}");
    }

    #endregion
}
