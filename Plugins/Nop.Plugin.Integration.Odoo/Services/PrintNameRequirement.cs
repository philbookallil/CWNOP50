namespace Nop.Plugin.Integration.Odoo.Services;

/// <summary>
/// What Odoo's <c>product.template.estore_print_name</c> asks of a product: whether the customer can, or must, type a
/// name to print.
/// </summary>
internal enum PrintNameRequirement
{
    /// <summary>No print name: the product has no mapping of the print-name attribute.</summary>
    None,

    /// <summary>The customer may type a name to print.</summary>
    Optional,

    /// <summary>The customer must type a name to print.</summary>
    Required
}
