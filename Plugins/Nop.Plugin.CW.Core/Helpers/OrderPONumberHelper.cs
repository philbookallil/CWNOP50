using Nop.Core.Domain.Attributes;
using Nop.Core.Domain.Catalog;
using Nop.Core.Domain.Orders;
using System.Net;
using System.Xml;

namespace Nop.Plugin.CW.Core.Helpers;

/// <summary>
/// The rules of the order's PO number that need no database
/// </summary>
public static class OrderPONumberHelper
{
    #region Constants

    /// <summary>
    /// The longest number an approver can enter, as long as a packname's PO number
    /// </summary>
    public const int MaxLength = 255;

    /// <summary>
    /// What nop writes between the rows of an order's checkout attribute description
    /// </summary>
    private const string RowSeparator = "<br />";

    #endregion

    #region Methods

    /// <summary>
    /// Whether a checkout attribute can hold the PO number: a one-line text box shown on every order. One that only
    /// some orders show (shippable products only, or under a condition) would leave the others without a number.
    /// </summary>
    /// <param name="attribute">The checkout attribute</param>
    public static bool IsUsable(CheckoutAttribute attribute)
        => attribute is { AttributeControlType: AttributeControlType.TextBox, ShippableProductRequired: false }
            && string.IsNullOrEmpty(attribute.ConditionAttributeXml);

    /// <summary>
    /// The longest number an approver can enter in an attribute
    /// </summary>
    /// <param name="attribute">The checkout attribute</param>
    public static int GetMaxLength(CheckoutAttribute attribute)
        => Math.Min(attribute.ValidationMaxLength ?? MaxLength, MaxLength);

    /// <summary>
    /// Whether a number is as long as its attribute asks
    /// </summary>
    /// <param name="attribute">The checkout attribute</param>
    /// <param name="poNumber">The number</param>
    public static bool HasValidLength(CheckoutAttribute attribute, string poNumber)
        => poNumber.Length >= (attribute.ValidationMinLength ?? 0) && poNumber.Length <= GetMaxLength(attribute);

    /// <summary>
    /// A number as kept: trimmed, without line breaks and characters XML cannot hold; null when nothing is left.
    /// nop's parser answers an empty string for a value it cannot write, which would drop the order's other attributes.
    /// </summary>
    /// <param name="poNumber">The number as typed</param>
    public static string Normalize(string poNumber)
    {
        if (string.IsNullOrWhiteSpace(poNumber))
            return null;

        var kept = new string(poNumber.Where(character => !char.IsControl(character) && XmlConvert.IsXmlChar(character)).ToArray()).Trim();

        return kept.Length == 0 ? null : kept;
    }

    /// <summary>
    /// Decides what the checkout does with the box when the cart is shown
    /// </summary>
    /// <param name="saved">The number the customer's cart has; null or empty when none</param>
    /// <param name="lastPrefill">The number filled in last; null or empty when none</param>
    /// <param name="packNamePONumber">The PO number of the one packname ordered for; null or empty when there is none, or the cart is for several</param>
    /// <returns>Whether the box changes, and the number it then has (empty for none)</returns>
    public static (bool Change, string PONumber) DecidePrefill(string saved, string lastPrefill, string packNamePONumber)
    {
        saved ??= string.Empty;
        lastPrefill ??= string.Empty;
        packNamePONumber ??= string.Empty;

        //typed by the customer
        if (saved.Length > 0 && saved != lastPrefill)
            return (false, saved);

        //already filled in; an empty box here is one the customer emptied
        if (packNamePONumber == lastPrefill)
            return (false, saved);

        //nothing to fill in, and nothing to take back
        if (saved.Length == 0 && packNamePONumber.Length == 0)
            return (false, saved);

        return (true, packNamePONumber);
    }

    /// <summary>
    /// Writes the number in the text an order shows for its checkout attributes. Only its own row is touched: writing the
    /// whole text again would use today's language and prices for the others.
    /// </summary>
    /// <param name="description">The order's checkout attribute description</param>
    /// <param name="attributeName">The attribute's name, in the order's language</param>
    /// <param name="oldPONumber">The number the order had; null when none</param>
    /// <param name="newPONumber">The number it has now</param>
    /// <returns>The description</returns>
    public static string ReplaceDescriptionRow(string description, string attributeName, string oldPONumber, string newPONumber)
    {
        var newRow = WebUtility.HtmlEncode($"{attributeName}: {newPONumber}");

        if (string.IsNullOrEmpty(description))
            return newRow;

        if (!string.IsNullOrEmpty(oldPONumber))
        {
            var rows = description.Split(RowSeparator);
            var index = Array.IndexOf(rows, WebUtility.HtmlEncode($"{attributeName}: {oldPONumber}"));

            //written under another name (the attribute was renamed, or the order placed in another language): the row
            //with the old number, when only one has it
            if (index < 0)
            {
                var ending = WebUtility.HtmlEncode($": {oldPONumber}");

                if (rows.Count(row => row.EndsWith(ending, StringComparison.Ordinal)) == 1)
                    index = Array.FindIndex(rows, row => row.EndsWith(ending, StringComparison.Ordinal));
            }

            if (index >= 0)
            {
                rows[index] = newRow;
                return string.Join(RowSeparator, rows);
            }
        }

        return $"{description}{RowSeparator}{newRow}";
    }

    #endregion
}
