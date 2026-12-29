using AwesomeAssertions;
using Nop.Core.Domain.Catalog;
using Nop.Plugin.Integration.Odoo.Services;
using NUnit.Framework;

namespace CW.Tests.Integration.Odoo;

/// <summary>
/// Whole product sync runs against a fake Odoo: every price of a product is converted with its tax, a product synced
/// before is converted though nothing moved in Odoo, and a product whose tax nop does not match is left alone.
/// </summary>
[TestFixture]
public class ProductSyncTaxTests : ProductSyncRunTestsBase
{
    private void EveryPriceIncludesGst()
    {
        var product = _products.Should().ContainSingle().Subject;
        product.Price.Should().Be(100.672m);
        product.OldPrice.Should().Be(132m);
        product.TaxCategoryId.Should().Be(6);
        product.IsTaxExempt.Should().BeFalse();
        _values.Should().ContainSingle().Which.PriceAdjustment.Should().Be(5.5m);
        _combinations.Should().ContainSingle().Which.OverriddenPrice.Should().Be(106.172m);
        _attributes[MarkerKey].Should().Be("17|2026-11-30 01:50:16|tax 10% ex>inc category 6|1 variants DB55DA3FC309");
        _errors.Should().BeEmpty();
    }

    [Test]
    public async Task A_new_product_gets_every_price_with_its_tax()
    {
        (await RunAsync()).Should().Be(new ProductSyncResult(1, 0, 0));

        EveryPriceIncludesGst();
    }

    [Test]
    public async Task A_product_synced_before_is_converted_once_though_odoo_did_not_change()
    {
        SyncedBefore();

        (await RunAsync()).Updated.Should().Be(1);
        EveryPriceIncludesGst();

        (await RunAsync()).Should().Be(new ProductSyncResult(0, 0, 1), "nothing is left to convert");
        EveryPriceIncludesGst();
    }

    [Test]
    public async Task A_tax_category_changed_in_nop_is_put_back_without_a_full_sync()
    {
        var product = SyncedBefore();
        await RunAsync();
        product.TaxCategoryId = 1;

        (await RunAsync()).Updated.Should().Be(1);

        EveryPriceIncludesGst();
    }

    [Test]
    public async Task A_product_nop_would_tax_at_another_rate_is_left_as_it_is()
    {
        var product = SyncedBefore();
        _nopRate = 0m;

        (await RunAsync()).Should().Be(new ProductSyncResult(0, 0, 1));

        product.Price.Should().Be(91.52m);
        product.TaxCategoryId.Should().Be(0);
        _combinations[0].OverriddenPrice.Should().Be(96.52m);
        _attributes[MarkerKey].Should().Be("17|2026-11-30 01:50:16");
        _productUpdates.Should().Be(0);
        _errors.Should().ContainSingle().Which.Should().Contain("Summit Jacket").And.Contain("not synced").And.Contain("nop charges 0%");
    }

    [Test]
    public async Task A_new_product_nop_would_tax_at_another_rate_is_not_created()
    {
        _nopRate = 0m;

        (await RunAsync()).Created.Should().Be(0);

        _products.Should().BeEmpty();
    }

    [Test]
    public async Task A_product_on_no_active_store_is_unpublished_whatever_its_tax()
    {
        var product = SyncedBefore();
        _nopRate = 0m;
        _jacket.StoreIds = [];

        (await RunAsync()).Updated.Should().Be(1);

        product.Published.Should().BeFalse();
        _errors.Should().BeEmpty();
    }

    [Test]
    public async Task A_product_without_tax_in_odoo_keeps_its_prices_and_is_exempt()
    {
        _jacket.TaxesId = [];

        await RunAsync();

        var product = _products.Should().ContainSingle().Subject;
        product.Price.Should().Be(91.52m);
        product.IsTaxExempt.Should().BeTrue();
        product.TaxCategoryId.Should().Be(0);
        _combinations[0].OverriddenPrice.Should().Be(96.52m);
        _information.Should().Contain(line => line.Contains("no sales tax in Odoo") && line.Contains("Summit Jacket"));
    }

    [Test]
    public async Task A_product_with_a_variant_that_could_not_be_saved_is_synced_again()
    {
        SyncedBefore();
        _combinationsFail = true;
        await RunAsync();
        _attributes.GetValueOrDefault(MarkerKey).Should().Be("unfinished");
        _combinations[0].OverriddenPrice = 96.52m;

        _combinationsFail = false;
        (await RunAsync()).Updated.Should().Be(1);

        EveryPriceIncludesGst();
    }

    [Test]
    public async Task A_sync_that_failed_between_two_changes_of_the_tax_settings_is_done_again()
    {
        SyncedBefore();
        await RunAsync();

        _nopPricesIncludeTax = false;
        _combinationsFail = true;
        await RunAsync();
        _products[0].Price.Should().Be(91.52m);

        _nopPricesIncludeTax = true;
        _combinationsFail = false;
        await RunAsync();

        EveryPriceIncludesGst();
    }

    [Test]
    public async Task Prices_follow_the_nop_setting_both_ways()
    {
        SyncedBefore();
        await RunAsync();

        _nopPricesIncludeTax = false;
        await RunAsync();
        _products[0].Price.Should().Be(91.52m);
        _values[0].PriceAdjustment.Should().Be(5m);
        _combinations[0].OverriddenPrice.Should().Be(96.52m);

        _nopPricesIncludeTax = true;
        await RunAsync();
        EveryPriceIncludesGst();
    }

    [TestCase(true)]
    [TestCase(false)]
    public async Task A_variant_no_longer_in_odoo_loses_its_own_price(bool hasLines)
    {
        SyncedBefore();
        _combinations.Add(new ProductAttributeCombination { Id = 401, ProductId = 1052, ManufacturerPartNumber = "ODOO_421", Sku = "S", OverriddenPrice = 91.52m });
        _combinations.Add(new ProductAttributeCombination { Id = 402, ProductId = 1052, Sku = "TYPED", OverriddenPrice = 50m });
        if (!hasLines)
        {
            _jacket.AttributeLineIds = [];
            _jacket.ProductVariantCount = 0;
        }

        await RunAsync();

        _combinations.Single(c => c.Id == 400).OverriddenPrice.Should().Be(hasLines ? 106.172m : null);
        _combinations.Single(c => c.Id == 401).OverriddenPrice.Should().BeNull();
        _combinations.Single(c => c.Id == 402).OverriddenPrice.Should().Be(50m, "it is not from Odoo");
    }

    [Test]
    public async Task A_combo_is_not_synced_as_a_product_without_tax()
    {
        _jacket.Type = "combo";
        _jacket.TaxesId = [];

        await RunAsync();

        _products.Should().BeEmpty();
        _errors.Should().ContainSingle().Which.Should().Contain("combo");
    }

    [Test]
    public async Task The_extra_of_a_print_name_follows_the_tax_also_on_a_product_that_did_not_change()
    {
        SyncedBefore();
        _settings.PrintNameProductAttributeId = 500;
        _settings.PrintNameChoiceProductAttributeId = 501;
        _jacket.PrintName = "optional";

        await RunAsync();
        var extra = _values.Single(v => v.Name == "Add Name");
        extra.PriceAdjustment.Should().Be(8.25m);

        extra.PriceAdjustment = 7.5m;
        (await RunAsync()).Updated.Should().Be(1);
        extra.PriceAdjustment.Should().Be(8.25m);
    }
}
