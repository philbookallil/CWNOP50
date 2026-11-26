using Microsoft.AspNetCore.Mvc.Rendering;
using Nop.Plugin.CW.Theme.Standard.Domain;
using Nop.Plugin.CW.ThemeCore.Areas.Admin.Models;
using Nop.Web.Framework.Mvc.ModelBinding;

namespace Nop.Plugin.CW.Theme.Standard.Areas.Admin.Models;

/// <summary>
/// Admin model for the CW.Standard theme settings page. Inherits the store-scope base
/// (BaseCwThemeSettingsModel) from CW.ThemeCore.
/// </summary>
public record StandardThemeSettingsModel : BaseCwThemeSettingsModel
{
    [NopResourceDisplayName("Plugins.CW.Theme.Standard.Fields.PageWidth")]
    public PageWidth PageWidth { get; set; }
    public bool PageWidth_OverrideForStore { get; set; }
    public SelectList AvailablePageWidths { get; set; }

    [NopResourceDisplayName("Plugins.CW.Theme.Standard.Fields.HeaderStyle")]
    public HeaderStyle HeaderStyle { get; set; }
    public bool HeaderStyle_OverrideForStore { get; set; }
    public SelectList AvailableHeaderStyles { get; set; }

    [NopResourceDisplayName("Plugins.CW.Theme.Standard.Fields.NavBarStyle")]
    public NavBarStyle NavBarStyle { get; set; }
    public bool NavBarStyle_OverrideForStore { get; set; }
    public SelectList AvailableNavBarStyles { get; set; }

    [NopResourceDisplayName("Plugins.CW.Theme.Standard.Fields.FooterStyle")]
    public FooterStyle FooterStyle { get; set; }
    public bool FooterStyle_OverrideForStore { get; set; }
    public SelectList AvailableFooterStyles { get; set; }

    [NopResourceDisplayName("Plugins.CW.Theme.Standard.Fields.HomeCategoriesBand")]
    public bool HomeCategoriesBand { get; set; }
    public bool HomeCategoriesBand_OverrideForStore { get; set; }

    [NopResourceDisplayName("Plugins.CW.Theme.Standard.Fields.QuantityBox")]
    public bool QuantityBox { get; set; }
    public bool QuantityBox_OverrideForStore { get; set; }

    [NopResourceDisplayName("Plugins.CW.Theme.Standard.Fields.SquareCorners")]
    public bool SquareCorners { get; set; }
    public bool SquareCorners_OverrideForStore { get; set; }
}
