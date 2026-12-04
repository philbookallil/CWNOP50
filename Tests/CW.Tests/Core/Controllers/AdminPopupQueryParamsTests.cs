using System.Reflection;
using AwesomeAssertions;
using Microsoft.AspNetCore.Mvc;
using Nop.Plugin.CW.Core.Areas.Admin.Controllers;
using Nop.Web.Framework.Mvc.Filters;
using NUnit.Framework;

namespace CW.Tests.Core.Controllers;

/// <summary>
/// Every CW.Core admin popup opened by GET validates the query parameters its view hands to the page that opened it
/// (the form and button to click, the fields to fill), as nop's own popups do: a malformed value is refused before the
/// popup renders. The views pass them as data (PopupRefreshViewsTests); this filter is the second layer
/// </summary>
[TestFixture]
public class AdminPopupQueryParamsTests
{
    /// <summary>
    /// The query parameters each popup's view hands to its opener, when they are not nop's default ("btnId", "formId")
    /// </summary>
    private static readonly Dictionary<string, string[]> _paramNames = new()
    {
        ["MultiStoreController.AssociateCustomerToPackNamePopup"] = ["customerIdInput", "customerNameInput"],
        ["SubsidyController.SubsidyTopupEditPopup"] = ["btnRefreshId"],
        ["SubsidyController.ProductGroupTopupEditPopup"] = ["btnRefreshId"],
        ["SubsidyController.SubsidyVariationEditPopup"] = ["btnRefreshId"]
    };

    /// <summary>
    /// The GET popups that hand no query parameter to their opener
    /// </summary>
    private static readonly HashSet<string> _noOpenerParams = ["MultiStoreController.CustomersWithNoPackNamePopup"];

    private static IEnumerable<MethodInfo> GetPopups() =>
        typeof(MultiStoreController).Assembly.GetTypes()
            .Where(type => typeof(Controller).IsAssignableFrom(type) && !type.IsAbstract)
            .SelectMany(type => type.GetMethods(BindingFlags.Instance | BindingFlags.Public | BindingFlags.DeclaredOnly))
            .Where(method => method.Name.EndsWith("Popup", StringComparison.Ordinal)
                && method.GetCustomAttribute<HttpPostAttribute>() == null);

    private static string NameOf(MethodInfo method) => $"{method.DeclaringType!.Name}.{method.Name}";

    [Test]
    public void TheCWCoreAssemblyHasGetPopups()
    {
        GetPopups().Should().HaveCount(17, "a new popup is added to the checks above, with the parameters its view hands to its opener");
    }

    [TestCaseSource(nameof(GetPopups))]
    public void AGetPopupValidatesTheQueryParametersItsViewHandsToItsOpener(MethodInfo popup)
    {
        var name = NameOf(popup);
        if (_noOpenerParams.Contains(name))
            Assert.Pass($"{name} hands no query parameter to its opener");

        var attribute = popup.GetCustomAttribute<ValidateQueryParamsAttribute>();
        attribute.Should().NotBeNull($"{name} hands query parameters to its opener");

        var validated = (string[])attribute!.Arguments![0]!;
        var expected = _paramNames.TryGetValue(name, out var names) ? names : [];
        validated.Should().BeEquivalentTo(expected, $"{name} must validate exactly the parameters its view hands to its opener");
    }
}
