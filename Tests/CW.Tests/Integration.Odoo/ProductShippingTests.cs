using AwesomeAssertions;
using Nop.Plugin.Integration.Odoo.Services;
using NUnit.Framework;

namespace CW.Tests.Integration.Odoo;

/// <summary>
/// Which products synced from Odoo are shipped: every one but a service, whatever its weight
/// </summary>
[TestFixture]
public class ProductShippingTests
{
    [TestCase("consu", true)]
    [TestCase("combo", true)]
    [TestCase("product", true)]
    [TestCase("", true)]
    [TestCase(null, true)]
    [TestCase("service", false)]
    [TestCase("Service", false)]
    public void Every_product_but_a_service_is_shipped(string? odooType, bool shipped) =>
        ProductSyncService.IsShipped(odooType!).Should().Be(shipped);

    [Test]
    public void The_product_sync_reads_the_product_type() =>
        OdooApiService.CoreProductFields.Should().Contain("type");
}
