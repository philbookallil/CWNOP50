using Nop.Core.Domain.Catalog;
using Nop.Core.Domain.Orders;
using Nop.Plugin.CW.Core.Domain.Exchanges;
using Nop.Plugin.CW.Core.Models.Exchanges;
using Nop.Plugin.CW.Core.Models.Exchanges.FeeRule;
using Nop.Services.Catalog;
using Nop.Web.Models.Catalog;

namespace Nop.Plugin.CW.Core.Helpers;

/// <summary>
/// Pure helper routines for the Exchanges and Returns feature (no service dependencies)
/// </summary>
public static class ExchangesHelper
{
    private static readonly IList<ReturnRequestStatus> _finalStatuses = new List<ReturnRequestStatus>
    {
        ReturnRequestStatus.ReturnAuthorized
    };

    public static string DetermineFeeTypeName(FeeType feeType) => feeType switch
    {
        FeeType.RepackagingFee => "Repackaging Fee",
        FeeType.ReShippingFee => "Redelivery Fee",
        FeeType.AdditionalFee => "Additional Fees",
        _ => "Unknown"
    };

    public static string DetermineFeeRuleOperatorName(FeeRuleOperator feeOperator) => feeOperator switch
    {
        FeeRuleOperator.FixedPrice => "Fixed Price",
        FeeRuleOperator.PerUnitsQuantity => "Per Units",
        _ => "Unknown"
    };

    public static string DetermineExchangeTypeName(ExchangeType exchangeType) => exchangeType switch
    {
        ExchangeType.DifferentStyle => "Different Style",
        ExchangeType.SameStyle => "Same Style",
        ExchangeType.Exact => "Exact Exchange",
        _ => null
    };

    public static string DetermineExchangeModeName(ExchangeReturnMode exchangeMode) => exchangeMode switch
    {
        ExchangeReturnMode.CreditNote => "Credit Note",
        ExchangeReturnMode.Exchange => "Exchange",
        _ => null
    };

    public static decimal CalculateFeeAmount(FeeRule feeItem, int itemsQuantity)
    {
        switch (feeItem.Operator)
        {
            case FeeRuleOperator.PerUnitsQuantity:
                //A rule with no band is not a band. Guarded here because this is the only fee arithmetic
                //in the system, and an unguarded divide gives int.MinValue rather than an error — which,
                //since fees are frozen at resolution, would be written into a charge row and outlive the
                //mistake.
                if (feeItem.UnitsQuantity <= 0)
                    return decimal.Zero;

                var quantityMultiplier = (int)Math.Ceiling((double)itemsQuantity / feeItem.UnitsQuantity);
                return quantityMultiplier * feeItem.Amount;

            case FeeRuleOperator.FixedPrice:
                return itemsQuantity > 0 ? feeItem.Amount : 0;

            default:
                return 0;
        }
    }

    public static decimal CalculateFeeAmount(FeeConceptItem feeItem, int itemsQuantity)
    {
        switch (feeItem.FeeOperator)
        {
            case FeeRuleOperator.PerUnitsQuantity:
                //See the FeeRule overload above.
                if (feeItem.FeeUnitsQuantity <= 0)
                    return decimal.Zero;

                var quantityMultiplier = (int)Math.Ceiling((double)itemsQuantity / feeItem.FeeUnitsQuantity);
                return quantityMultiplier * feeItem.FeeAmount;

            case FeeRuleOperator.FixedPrice:
                return itemsQuantity > 0 ? feeItem.FeeAmount : 0;

            default:
                return 0;
        }
    }

    public static decimal CalculatePriceDifference(ReturnRequestGatherInfoModel.ReturnedOrderItemModel returnedItem)
    {
        var replacementItem = returnedItem.ReplacementProduct;

        if (replacementItem != null)
        {
            var quantity = returnedItem.ReturnedQuantity;
            var replacementTotalPrice = quantity * replacementItem.UnitPrice;
            var currentItemTotalPrice = quantity * returnedItem.UnitPrice;

            return replacementTotalPrice - currentItemTotalPrice;
        }

        return 0;
    }

    public static bool IsFinalReturnRequestStatus(ReturnRequestStatus status)
    {
        return _finalStatuses.Any(s => s == status);
    }

    /// <summary>
    /// Whether a status closes the return without an outcome: nothing is credited, exchanged or charged for it
    /// </summary>
    /// <param name="status">Return request status</param>
    /// <returns>True for Rejected and Cancelled</returns>
    public static bool IsRejectedReturnRequestStatus(ReturnRequestStatus status)
    {
        return status is ReturnRequestStatus.RequestRejected or ReturnRequestStatus.Cancelled;
    }

    /// <summary>
    /// Whether an authorised return puts the returned goods back in stock: the reason, the action and the status
    /// rules all have to say so
    /// </summary>
    /// <param name="statusRule">The rule of the status the return is set to</param>
    /// <param name="reasonRule">The rule of the return's reason</param>
    /// <param name="actionRule">The rule of the return's action</param>
    /// <returns>True when all three rules exist and tick Back in stock</returns>
    public static bool IsBackInStock(ReturnStatusRule statusRule, ReturnReasonRule reasonRule, ReturnActionRule actionRule)
    {
        return statusRule is { BackInStock: true }
            && reasonRule is { BackInStock: true }
            && actionRule is { BackInStock: true };
    }

    public static int DetermineFeeRuleQuantity(FeeRule feeRule, ReturnRequest returnRequest, ReturnRequestItem returnRequestItem)
    {
        var qty = returnRequest.Quantity;
        switch (feeRule.FeeType)
        {
            case FeeType.RepackagingFee:
                if (returnRequestItem.StaffRepackQty.HasValue)
                    qty = returnRequestItem.StaffRepackQty.Value;
                break;
            case FeeType.ReShippingFee:
                if (returnRequestItem.StaffShipQty.HasValue)
                    qty = returnRequestItem.StaffShipQty.Value;
                break;
        }
        return qty;
    }

    public static decimal DetermineReturnedItemPrice(OrderItem returnedItem, bool inclTax = true)
    {
        return inclTax ? returnedItem.UnitPriceInclTax : returnedItem.UnitPriceExclTax;
    }

    /// <summary>
    /// Whether the replacement picker has any attribute to put on screen for this product.
    /// </summary>
    /// <remarks>
    /// Was "Count >= 0", which is true for every non-null list, so the guard never guarded anything
    /// and an attribute-free product rendered an empty attributes block. Rental periods and gift card
    /// details used to be ORed in here, but the picker has never had fields for either; they are now
    /// reported by ReplacementProductOptionsModel.UncollectableRequiredOptions instead.
    /// </remarks>
    public static bool HasProductAttributes(ProductDetailsModel productDetails)
    {
        return productDetails?.ProductAttributes != null && productDetails.ProductAttributes.Count > 0;
    }

    /// <summary>
    /// Whether staff may give a return line this requested action for this reason: one the store offers for the
    /// reason (the storefront wizard's rule), or the line's saved pair left as it is.
    /// </summary>
    /// <remarks>
    /// The saved pair is allowed so a return keeps saving after the store's rules change; it does not carry over to
    /// another reason, so changing the reason means choosing an action that reason offers.
    /// </remarks>
    /// <param name="actionId">The action chosen</param>
    /// <param name="reasonId">The reason chosen</param>
    /// <param name="offeredActionIds">The actions the store offers for that reason</param>
    /// <param name="savedReasonId">The reason saved on the line; 0 when the line has none</param>
    /// <param name="savedActionId">The action saved on the line; 0 when the line has none</param>
    /// <returns>True when the action may be saved</returns>
    public static bool IsReturnActionAllowed(int actionId, int reasonId, IEnumerable<int> offeredActionIds, int savedReasonId, int savedActionId)
    {
        if (actionId <= 0)
            return false;

        return offeredActionIds.Contains(actionId) || (reasonId == savedReasonId && actionId == savedActionId);
    }

    /// <summary>
    /// The text a returned order line carries over to its replacement: for each of the replacement's options that take no
    /// values (nop's non-combinable options: a text box, a date, a file), the text the returned line has for an option of
    /// the same product attribute, such as the name printed for the person
    /// </summary>
    /// <remarks>
    /// Both options must take no values: a returned dropdown's value id is never carried as text. Blank text is not
    /// carried, so a required option without it stays missing.
    /// </remarks>
    /// <param name="returnedMappings">The returned product's attribute mappings</param>
    /// <param name="returnedValues">The values the returned line has for one of those mappings, by mapping id</param>
    /// <param name="replacementMappings">The replacement product's attribute mappings</param>
    /// <returns>Replacement mapping id -> the text it carries; an option the returned line has no text for is left out</returns>
    public static IDictionary<int, string> FindCarriedTextOptions(IEnumerable<ProductAttributeMapping> returnedMappings,
        Func<int, IList<string>> returnedValues,
        IEnumerable<ProductAttributeMapping> replacementMappings)
    {
        ArgumentNullException.ThrowIfNull(returnedMappings);
        ArgumentNullException.ThrowIfNull(returnedValues);
        ArgumentNullException.ThrowIfNull(replacementMappings);

        var textByAttributeId = new Dictionary<int, string>();

        foreach (var mapping in returnedMappings.Where(mapping => mapping.IsNonCombinable()))
        {
            var enteredText = returnedValues(mapping.Id)?.FirstOrDefault();
            if (!string.IsNullOrWhiteSpace(enteredText))
                textByAttributeId.TryAdd(mapping.ProductAttributeId, enteredText);
        }

        var carried = new Dictionary<int, string>();

        foreach (var mapping in replacementMappings.Where(mapping => mapping.IsNonCombinable()))
            if (textByAttributeId.TryGetValue(mapping.ProductAttributeId, out var carriedText))
                carried[mapping.Id] = carriedText;

        return carried;
    }

    /// <summary>
    /// The values a replacement's choices take: the choice of each text option the returned line carries text for, so
    /// that the text shows (an "add a name" checkbox ticked for the name it carries). A choice whose text option carries
    /// nothing is left unset.
    /// </summary>
    /// <param name="carriedTexts">Replacement mapping id -> the text it carries (<see cref="FindCarriedTextOptions"/>)</param>
    /// <param name="choices">Text option mapping id -> the choice it applies under</param>
    /// <returns>Choice mapping id -> the values it takes</returns>
    public static IDictionary<int, IList<int>> FindCarriedChoices(IDictionary<int, string> carriedTexts, IDictionary<int, TextOptionChoice> choices)
    {
        ArgumentNullException.ThrowIfNull(carriedTexts);
        ArgumentNullException.ThrowIfNull(choices);

        var carried = new Dictionary<int, IList<int>>();

        foreach (var (textMappingId, choice) in choices)
            if (carriedTexts.ContainsKey(textMappingId))
                carried[choice.ChoiceMappingId] = carried.TryGetValue(choice.ChoiceMappingId, out var valueIds)
                    ? valueIds.Union(choice.ValueIds).ToList()
                    : choice.ValueIds.ToList();

        return carried;
    }

    /// <summary>
    /// The replacement's options that only show a text option (an "add a name" checkbox). The exchange sets them from
    /// the text the returned line carries (<see cref="FindCarriedChoices"/>), so the customer never chooses them: the
    /// picker has nowhere to type the text they would ask for.
    /// </summary>
    /// <param name="choices">Text option mapping id -> the choice it applies under</param>
    /// <returns>The mapping ids of those options</returns>
    public static ISet<int> GetChoiceMappingIds(IDictionary<int, TextOptionChoice> choices)
    {
        ArgumentNullException.ThrowIfNull(choices);

        return choices.Values.Select(choice => choice.ChoiceMappingId).ToHashSet();
    }
}