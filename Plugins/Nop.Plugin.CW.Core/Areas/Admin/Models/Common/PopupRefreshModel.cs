using Nop.Web.Framework.Models;

namespace Nop.Plugin.CW.Core.Areas.Admin.Models.Common;

/// <summary>
/// What a CW admin popup does to the page that opened it once its save has succeeded
/// (<c>Areas/Admin/Views/Shared/_PopupRefresh.cshtml</c>). The ids and names come from the link that opened the popup,
/// so the page hands them to its script as data and never writes them into it
/// </summary>
public partial record PopupRefreshModel : BaseNopModel
{
    #region Properties

    /// <summary>
    /// The id or name of the opener's form that holds the button to click (<see cref="ButtonName"/>)
    /// </summary>
    public string FormId { get; set; }

    /// <summary>
    /// The id or name, inside <see cref="FormId"/>, of the button that refreshes the opener
    /// </summary>
    public string ButtonName { get; set; }

    /// <summary>
    /// The id of the opener's button that refreshes it, when the popup is not given a form
    /// </summary>
    public string ButtonId { get; set; }

    /// <summary>
    /// The id of the opener's element that shows <see cref="Name"/>
    /// </summary>
    public string NameElementId { get; set; }

    /// <summary>
    /// The text the opener shows in <see cref="NameElementId"/>
    /// </summary>
    public string Name { get; set; }

    /// <summary>
    /// The id of the opener's field that takes <see cref="Value"/>; its change event is raised
    /// </summary>
    public string ValueElementId { get; set; }

    /// <summary>
    /// The value put in <see cref="ValueElementId"/>
    /// </summary>
    public string Value { get; set; }

    #endregion
}
