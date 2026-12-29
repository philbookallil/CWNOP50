using Nop.Plugin.CW.Core.Constants;
using Nop.Services.Localization;

namespace Nop.Plugin.CW.Core.Extensions;

/// <summary>
/// Extensions of nop's localization service
/// </summary>
public static class LocalizationServiceExtensions
{
    /// <summary>
    /// The payment method of an order as it is shown. An order subsidy paid for in full has no payment plugin, so nop
    /// shows the system name kept on the order; this gives that name's text.
    /// </summary>
    /// <param name="localizationService">Localization service</param>
    /// <param name="paymentMethod">The payment method as nop shows it</param>
    /// <param name="languageId">Language identifier; null for the working language</param>
    /// <returns>
    /// A task that represents the asynchronous operation; the task result contains the text, or the value it was given for
    /// any other payment method
    /// </returns>
    public static async Task<string> GetOrderPaymentMethodTextAsync(this ILocalizationService localizationService,
        string paymentMethod, int? languageId = null)
    {
        var resourceKey = paymentMethod switch
        {
            CWPaymentMethodSystemNames.SUBSIDY => "Plugins.CW.Core.Order.PaymentMethod.Subsidy",
            CWPaymentMethodSystemNames.SUBSIDY_AND_CREDIT_NOTE => "Plugins.CW.Core.Order.PaymentMethod.SubsidyAndCreditNote",
            _ => null
        };

        if (resourceKey == null)
            return paymentMethod;

        return languageId.HasValue
            ? await localizationService.GetResourceAsync(resourceKey, languageId.Value)
            : await localizationService.GetResourceAsync(resourceKey);
    }
}
