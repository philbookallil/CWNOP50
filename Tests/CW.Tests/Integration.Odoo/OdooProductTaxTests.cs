using AwesomeAssertions;
using Nop.Core.Domain.Catalog;
using Nop.Core.Domain.Tax;
using Nop.Plugin.Integration.Odoo.Models.Responses;
using Nop.Plugin.Integration.Odoo.Services;
using NUnit.Framework;

namespace CW.Tests.Integration.Odoo;

/// <summary>
/// How an Odoo price becomes a nop price, and which products have a tax the sync can work with.
/// </summary>
[TestFixture]
public class OdooProductTaxTests
{
    #region Utilities

    private const int Gst = 1;
    private const int GstIncluded = 2;
    private const int GstFree = 3;
    private const int Levy = 4;
    private const int OtherGst = 5;
    private const int Rebate = 6;

    private static readonly TaxCategory Category = new() { Id = 6, Name = "GST" };

    private static OdooTaxResponse Tax(int id, string name, double amount, string type = "percent", bool included = false) =>
        new() { Id = id, Name = name, Amount = amount, AmountType = type, PriceInclude = included };

    private static readonly OdooTaxResponse[] Taxes =
    {
        Tax(Gst, "10% GST", 10), Tax(GstIncluded, "10% GST INC", 10, included: true), Tax(GstFree, "0% F", 0),
        Tax(Levy, "Levy", 2.5, "fixed"), Tax(OtherGst, "15%", 15), Tax(Rebate, "Rebate", -5)
    };

    private static OdooProductTaxRules Rules(bool nopIncludesTax = true, bool category = true, string? rateError = null, params decimal[] nopRates) =>
        new(Taxes, nopIncludesTax, category ? Category : null, nopRates.Length > 0 ? nopRates : [10m], rateError);

    #endregion

    #region Prices

    [TestCase(false, true, 91.52, 100.672, TestName = "Odoo without tax, nop with it: the tax is added")]
    [TestCase(true, false, 110, 100, TestName = "Odoo with tax, nop without it: the tax is taken out")]
    [TestCase(true, true, 99.95, 99.95, TestName = "Both with tax: the price is copied")]
    [TestCase(false, false, 91.52, 91.52, TestName = "Both without tax: the price is copied")]
    public void A_price_is_converted_only_when_odoo_and_nop_differ(bool odooIncludes, bool nopIncludes, double odooPrice, double nopPrice)
    {
        new OdooProductTax(10m, odooIncludes, nopIncludes, 6).ToNopPrice(odooPrice).Should().Be((decimal)nopPrice);
    }

    [Test]
    public void A_product_without_tax_keeps_its_price()
    {
        OdooProductTax.None.ToNopPrice(91.52).Should().Be(91.52m);
    }

    [TestCase(10)]
    [TestCase(15)]
    public void Odoo_gets_back_the_price_it_sent_with_and_without_a_print_name(int rate)
    {
        var tax = new OdooProductTax(rate, false, true, 6);

        for (var cents = 1; cents <= 30000; cents += 7)
        {
            var price = cents / 100m;
            const decimal extra = 7.55m;

            SentToOdoo(tax.ToNopPrice((double)price)).Should().Be(price);
            SentToOdoo(tax.ToNopPrice((double)price) + tax.ToNopPrice((double)extra)).Should().Be(price + extra);
        }

        // nop rounds the unit price to cents, and the send takes the tax out of the line and rounds it
        decimal SentToOdoo(decimal nopPrice)
        {
            var unitPrice = Math.Round(nopPrice, 2);
            return OdooOrderPayloadRules.UnitPrice(unitPrice * 3 / (1 + rate / 100m), 3);
        }
    }

    #endregion

    #region The product's nop tax

    [Test]
    public void A_taxed_product_gets_the_category_and_is_not_exempt()
    {
        var product = new Product { TaxCategoryId = 0, IsTaxExempt = true };
        var tax = new OdooProductTax(10m, false, true, 6);

        tax.ApplyTo(product).Should().BeTrue();
        product.TaxCategoryId.Should().Be(6);
        product.IsTaxExempt.Should().BeFalse();
        tax.ApplyTo(product).Should().BeFalse("nothing is left to change");
    }

    [Test]
    public void A_product_without_tax_is_exempt_and_has_no_category()
    {
        var product = new Product { TaxCategoryId = 6 };

        OdooProductTax.None.ApplyTo(product).Should().BeTrue();
        product.TaxCategoryId.Should().Be(0, "nop takes a category's tax out of the price even of an exempt product");
        product.IsTaxExempt.Should().BeTrue();
    }

    #endregion

    #region The change marker

    [Test]
    public void The_marker_moves_with_everything_that_changes_a_price()
    {
        var tax = new OdooProductTax(10m, false, true, 6);

        new[]
        {
            tax, tax with { Rate = 12.5m }, tax with { OdooPricesIncludeTax = true },
            tax with { NopPricesIncludeTax = false }, tax with { TaxCategoryId = 7 }, OdooProductTax.None
        }.Select(t => t.Marker).Should().OnlyHaveUniqueItems();
    }

    [Test]
    [SetCulture("de-DE")]
    public void The_marker_does_not_follow_the_servers_language()
    {
        new OdooProductTax(12.5m, false, true, 6).Marker.Should().Be("tax 12.5% ex>inc category 6");
    }

    [Test]
    public void A_product_synced_before_the_tax_was_read_is_not_unchanged()
    {
        var product = new OdooProductResponse { SyncRevision = 17, WriteDate = "2026-11-30 01:50:16" };

        ProductSyncService.GetSyncMarker(product, OdooProductTax.None).Should().Be("17|2026-11-30 01:50:16|no tax|0 variants E3B0C44298FC")
            .And.NotBe("17|2026-11-30 01:50:16");
    }

    [Test]
    public void The_marker_follows_the_variants_and_not_their_order()
    {
        static string MarkerOf(params int[] variantIds) =>
            ProductSyncService.GetSyncMarker(new OdooProductResponse { ProductVariantIds = [.. variantIds] }, OdooProductTax.None);

        MarkerOf(421, 420).Should().Be(MarkerOf(420, 421));
        new[] { MarkerOf(420, 421), MarkerOf(420), MarkerOf(420, 422), MarkerOf() }.Should().OnlyHaveUniqueItems();
    }

    #endregion

    #region Which tax a product has

    [Test]
    public void One_percentage_tax_is_read_with_its_own_basis()
    {
        Rules().Resolve([Gst]).Should().Be((new OdooProductTax(10m, false, true, 6), null));
        Rules().Resolve([GstIncluded]).Should().Be((new OdooProductTax(10m, true, true, 6), null));
    }

    [Test]
    public void No_tax_and_a_zero_tax_are_no_tax_even_with_no_category_chosen()
    {
        var rules = Rules(category: false);

        rules.Resolve([]).Should().Be((OdooProductTax.None, null));
        rules.Resolve(null).Should().Be((OdooProductTax.None, null));
        rules.Resolve([GstFree]).Should().Be((OdooProductTax.None, null));
        Rules().Resolve([GstFree, Gst]).Tax.Rate.Should().Be(10m);
    }

    [TestCase(new[] { 99 }, "99 could not be read")]
    [TestCase(new[] { Gst, OtherGst }, "2 sales taxes")]
    [TestCase(new[] { Levy }, "not a percentage")]
    [TestCase(new[] { Rebate }, "negative")]
    public void A_tax_the_sync_cannot_work_with_is_a_problem(int[] taxIds, string says)
    {
        var (tax, problem) = Rules().Resolve(taxIds);

        tax.Should().BeNull();
        problem.Should().Contain(says);
    }

    [Test]
    public void A_taxed_product_needs_the_tax_category()
    {
        Rules(category: false).Resolve([Gst]).Problem.Should().Contain("no nop tax category is chosen");
    }

    [TestCase(new[] { 0.0 }, "nop charges 0%")]
    [TestCase(new[] { 15.0 }, "nop charges 15%")]
    [TestCase(new[] { 10.0, 15.0 }, "nop charges 10% / 15%")]
    public void Nop_must_charge_odoos_rate_in_every_linked_store(double[] nopRates, string says)
    {
        var (tax, problem) = Rules(nopRates: nopRates.Select(r => (decimal)r).ToArray()).Resolve([Gst]);

        tax.Should().BeNull();
        problem.Should().Contain("is 10%").And.Contain(says);
    }

    [Test]
    public void A_rate_nop_cannot_say_is_a_problem_of_taxed_products_only()
    {
        var rules = Rules(rateError: "Address is not set");

        rules.Resolve([Gst]).Problem.Should().Contain("Address is not set");
        rules.Resolve([GstFree]).Problem.Should().BeNull();
    }

    #endregion

    #region What is asked of Odoo

    [Test]
    public void The_product_fetch_asks_for_the_sales_taxes()
    {
        OdooApiService.CoreProductFields.Should().Contain("taxes_id");
        OdooApiService.TaxFields.Should().BeEquivalentTo("id", "name", "amount", "amount_type", "price_include");
    }

    #endregion
}
