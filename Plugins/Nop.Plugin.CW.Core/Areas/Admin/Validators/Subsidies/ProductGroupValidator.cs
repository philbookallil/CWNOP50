using FluentValidation;
using Nop.Plugin.CW.Core.Areas.Admin.Models.Subsidies;
using Nop.Services.Localization;
using Nop.Web.Framework.Validators;

namespace Nop.Plugin.CW.Core.Areas.Admin.Validators.Subsidies;

public partial class ProductGroupValidator : BaseNopValidator<ProductGroupModel>
{
    /// <summary>
    /// The longest colour a product group stores, the length of a hash and six digits. The form does not check the digits
    /// </summary>
    public const int MaximumColourLength = 7;

    public ProductGroupValidator(ILocalizationService localizationService)
    {
        RuleFor(x => x.Name).NotEmpty().WithMessageAwait(localizationService.GetResourceAsync("Plugins.CW.Core.Admin.ProductGroups.ProductGroup.Field.Name.Required"));
        RuleFor(x => x.Name).MaximumLength(SubsidyValidator.MaximumNameLength);
        RuleFor(x => x.Description).MaximumLength(SubsidyValidator.MaximumDescriptionLength);
        RuleFor(x => x.Colour).MaximumLength(MaximumColourLength);
    }
}
