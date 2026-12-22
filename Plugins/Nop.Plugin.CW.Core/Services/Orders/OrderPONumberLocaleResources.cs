namespace Nop.Plugin.CW.Core.Services.Orders;

/// <summary>
/// The text of the order's PO number, installed with the plugin's other resources
/// </summary>
public static class OrderPONumberLocaleResources
{
    /// <summary>
    /// Every resource of the order's PO number, by key
    /// </summary>
    public static Dictionary<string, string> Resources => new()
    {
        //store settings, Order PO number card
        ["Plugins.CW.Core.Admin.MultiStores.Settings.OrderPONumberSection"] = "Order PO number",
        ["Plugins.CW.Core.Admin.MultiStores.Settings.OrderPONumberAttributeId"] = "Checkout attribute for the PO number",
        ["Plugins.CW.Core.Admin.MultiStores.Settings.OrderPONumberAttributeId.Hint"] = "The checkout attribute (Catalog, Attributes, Checkout attributes) the customer types the order's PO number in. Only one-line text boxes shown on every order can be chosen: not limited to shippable products, and without a condition. Whether the number is required, and its length, are set on the attribute. Stores with different rules need an attribute each, limited to the store. The box is filled in with the packname's PO number when the order is for one packname.",
        ["Plugins.CW.Core.Admin.MultiStores.Settings.OrderPONumberAttributeId.None"] = "None (orders have no PO number of their own)",
        ["Plugins.CW.Core.Admin.MultiStores.Settings.OrderPONumberByApprover"] = "The approver can enter it",
        ["Plugins.CW.Core.Admin.MultiStores.Settings.OrderPONumberByApprover.Hint"] = "The approver of an order can enter its PO number, or correct it, when accepting the order. If the number is required, a customer whose branch or department has an approval rule can leave it empty at checkout, and the order cannot be accepted without it. An order that turns out to need no approval (under the rule's amount, paid another way, or with the replacement of a return) can then be placed without a number.",

        //checkout
        ["Plugins.CW.Core.OrderPONumber.LeaveForApprover"] = "{0} (or leave it empty for your approver to enter)",

        //order notes
        ["Plugins.CW.Core.OrderPONumber.Note.Entered"] = "PO number {0} entered by {1}.",
        ["Plugins.CW.Core.OrderPONumber.Note.Changed"] = "PO number changed from {0} to {1} by {2}.",

        //approver's page and admin order page
        ["Plugins.CW.Core.OrderApproval.Result.PONumberRequired"] = "Please enter the PO number before you accept the order.",
        ["Plugins.CW.Core.OrderApproval.Result.PONumberInvalid"] = "This PO number is too short or too long. Please check it.",
        ["Plugins.CW.Core.Admin.OrderApproval.Result.PONumberRequired"] = "Please enter the PO number before you approve the order.",
        ["Plugins.CW.Core.Admin.OrderApproval.Result.PONumberInvalid"] = "This PO number is shorter or longer than its checkout attribute allows."
    };
}
