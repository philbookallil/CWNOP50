namespace CW.Tests.Integration.Odoo;

/// <summary>
/// Real answers of the addon's <c>estore_order_status</c>, read from the staging instance and kept in
/// <c>Fixtures/OdooStatus/</c> beside this file (embedded in this assembly).
/// </summary>
internal static class OdooStatusFixtures
{
    /// <summary>NOP-5054: one delivery done, packed in a satchel whose con note is TESTBOX148; no invoice.</summary>
    public static string Delivered5054 => Read("status_NOP-5054_delivered_satchel.json");

    /// <summary>NOP-5055: two sales orders, three deliveries done (one a backorder), one posted invoice.</summary>
    public static string BackorderInvoiced5055 => Read("status_NOP-5055_backorder_invoiced.json");

    /// <summary>NOP-5056: a delivery still waiting, with no items, and an address to check.</summary>
    public static string Waiting5056 => Read("status_NOP-5056_waiting_address_to_check.json");

    /// <summary>An order Odoo does not have.</summary>
    public static string NotFound => Read("status_not_found.json");

    private static string Read(string fileName)
    {
        using var stream = typeof(OdooStatusFixtures).Assembly.GetManifestResourceStream($"OdooStatus.{fileName}")
            ?? throw new InvalidOperationException($"The fixture {fileName} is not embedded.");
        using var reader = new StreamReader(stream);

        return reader.ReadToEnd();
    }
}
