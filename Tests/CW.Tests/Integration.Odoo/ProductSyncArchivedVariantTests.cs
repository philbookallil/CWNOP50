using AwesomeAssertions;
using Nop.Core.Domain.Catalog;
using Nop.Plugin.Integration.Odoo.Models.Responses;
using NUnit.Framework;

namespace CW.Tests.Integration.Odoo;

/// <summary>
/// What a sync does with the variants a product no longer has in Odoo: they stay in nop and can no longer be ordered
/// </summary>
[TestFixture]
public class ProductSyncArchivedVariantTests : ProductSyncRunTestsBase
{
    private const string OrderableKey = "CW.OrderableCombinations";

    /// <summary>A jacket in sizes S and XXL</summary>
    [SetUp]
    public void TwoSizes()
    {
        _options.Insert(0, new ProductTemplateAttributeValueResponse { Id = 91, Name = "S", PtavActive = true, Attribute = new Many2One { Id = 9, Name = "Size" } });
        SetVariants(Variant(420, 92), Variant(421, 91));
        _mappings[0].IsRequired = true;
    }

    private static ProductVariantResponse Variant(int id, int optionId) =>
        new() { Id = id, Active = true, LstPrice = 96.52, DefaultCode = $"SJ-{id}", ProductTemplateAttributeValueIds = [optionId] };

    /// <summary>The product's variants in Odoo that are not archived. Its revision and write date do not move.</summary>
    private void SetVariants(params ProductVariantResponse[] variants)
    {
        _variants = [.. variants];
        _jacket.ProductVariantIds = [.. variants.Select(v => v.Id)];
        _jacket.ProductVariantCount = variants.Length;
    }

    [Test]
    public async Task Every_variant_Odoo_has_can_be_ordered()
    {
        await RunAsync();

        _attributes[OrderableKey].Should().Be("400,401");
        _warnings.Should().BeEmpty();
    }

    [Test]
    public async Task A_variant_archived_in_Odoo_is_found_at_the_next_sync_and_can_no_longer_be_ordered()
    {
        await RunAsync();
        SetVariants(_variants[0]);

        (await RunAsync()).Updated.Should().Be(1, "archiving a variant does not change the product's own date in Odoo");

        _attributes[OrderableKey].Should().Be("400");
        _combinations.Should().HaveCount(2, "past orders and returns read it");
        _combinations[1].OverriddenPrice.Should().BeNull();
        _information.Should().Contain(line => line.Contains("1 variant(s) of Summit Jacket can be ordered") && line.Contains("no longer: SJ-421"));

        (await RunAsync()).Skipped.Should().Be(1);
    }

    [Test]
    public async Task A_variant_restored_in_Odoo_can_be_ordered_again()
    {
        await RunAsync();
        var both = _variants.ToArray();
        SetVariants(both[0]);
        await RunAsync();

        SetVariants(both);
        await RunAsync();

        _attributes[OrderableKey].Should().Be("400,401");
        _combinations.Should().HaveCount(2);
        _combinations[1].OverriddenPrice.Should().Be(106.172m);
    }

    [Test]
    public async Task A_variant_created_again_in_Odoo_takes_over_the_combination_with_its_options()
    {
        await RunAsync();

        SetVariants(_variants[0], Variant(430, 91));
        await RunAsync();

        _combinations.Should().HaveCount(2, "nop would find the old one first, and it cannot be ordered");
        _combinations[1].ManufacturerPartNumber.Should().Be("ODOO_430");
        _combinations[1].Sku.Should().Be("SJ-430");
        _attributes[OrderableKey].Should().Be("400,401");
    }

    [Test]
    public async Task Combinations_generated_again_in_nop_are_linked_to_their_variants_at_the_next_full_sync()
    {
        await RunAsync();
        var generated = _combinations.Select((c, i) => new ProductAttributeCombination { Id = 410 + i, ProductId = 1052, AttributesXml = c.AttributesXml }).ToList();
        _combinations.Clear();
        _combinations.AddRange(generated);

        _jacket.SyncRevision++;
        await RunAsync();

        _combinations.Select(c => c.ManufacturerPartNumber).Should().Equal("ODOO_420", "ODOO_421");
        _attributes[OrderableKey].Should().Be("410,411");
    }

    [Test]
    public async Task A_product_whose_options_were_removed_in_Odoo_cannot_be_ordered_until_they_are_deleted_in_nop()
    {
        await RunAsync();
        _options.RemoveAll(o => o.Attribute.Name == "Size");
        SetVariants(new ProductVariantResponse { Id = 440, Active = true, LstPrice = 91.52, ProductTemplateAttributeValueIds = [] });
        _jacket.AttributeLineIds = [];

        await RunAsync();

        _attributes[OrderableKey].Should().Be("none");
        _warnings.Should().ContainSingle(line => line.Contains("Summit Jacket: it cannot be ordered with Size, which the product does not have, or hides, in Odoo"));

        // the option and its combinations deleted in nop
        _mappings.Clear();
        _combinations.Clear();
        _warnings.Clear();
        await RunAsync();

        _attributes.Should().NotContainKey(OrderableKey);
        _warnings.Should().BeEmpty();
    }

    [Test]
    public async Task A_variant_with_a_new_option_in_Odoo_gets_a_new_combination_and_keeps_the_one_it_had()
    {
        await RunAsync();
        var before = _combinations.Select(c => c.AttributesXml).ToList();

        await AddColourAsync();

        var colour = _mappings.Single(m => m.ProductAttributeId == 101);
        colour.IsRequired.Should().BeTrue("the product page asks for it");
        _combinations.Take(2).Select(c => c.AttributesXml).Should().Equal(before, "past orders and orders not sent yet are found by it");
        _combinations.Select(c => c.ManufacturerPartNumber).Should().Equal("ODOO_420", "ODOO_421", "ODOO_420", "ODOO_421");
        _combinations.Skip(2).Should().OnlyContain(c => c.AttributesXml.Contains($"ID=\"{colour.Id}\"") && c.AttributesXml.Contains("ID=\"200\""));
        _attributes[OrderableKey].Should().Be("402,403");
        _information.Should().NotContain(line => line.Contains("no longer: ") || line.Contains("no longer sold"), "both sizes are still sold");
        _warnings.Should().BeEmpty();

        _jacket.SyncRevision++;
        await RunAsync();
        _combinations.Should().HaveCount(4);
        _attributes[OrderableKey].Should().Be("402,403");
    }

    [Test]
    public async Task An_option_removed_in_Odoo_from_variants_it_keeps_stays_in_nop()
    {
        await RunAsync();
        await AddColourAsync();
        await RemoveColourAsync();

        _combinations.Should().HaveCount(4);
        _attributes[OrderableKey].Should().Be("402,403", "the product page still asks for the colour");
        _warnings.Should().BeEmpty();
    }

    [Test]
    public async Task A_new_size_that_lacks_an_option_nop_still_asks_for_is_reported()
    {
        await RunAsync();
        await AddColourAsync();
        await RemoveColourAsync();
        _options.Add(new ProductTemplateAttributeValueResponse { Id = 93, Name = "M", PtavActive = true, Attribute = new Many2One { Id = 9, Name = "Size" } });
        SetVariants([.. _variants, Variant(422, 93)]);

        await RunAsync();

        _warnings.Should().ContainSingle(line => line.Contains("1 of its 3 variant(s) cannot be ordered with Color"));
    }

    [Test]
    public async Task A_size_renamed_in_Odoo_is_sold_by_its_new_name_and_past_orders_find_the_old_one()
    {
        await RunAsync();
        var before = _combinations[1].AttributesXml;
        _options.Single(o => o.Id == 91).Name = "Small";

        _jacket.SyncRevision++;
        await RunAsync();

        _combinations.Should().HaveCount(3);
        _combinations[1].AttributesXml.Should().Be(before);
        _combinations[1].ManufacturerPartNumber.Should().Be("ODOO_421", "an order not sent yet is still for that variant");
        _combinations[2].ManufacturerPartNumber.Should().Be("ODOO_421");
        _attributes[OrderableKey].Should().Be("400,402");
        _warnings.Should().BeEmpty();
    }

    [Test]
    public async Task An_option_renamed_in_Odoo_is_sold_once_the_old_one_is_deleted_in_nop()
    {
        await RunAsync();
        foreach (var option in _options.Where(o => o.Attribute.Name == "Size"))
            option.Attribute = new Many2One { Id = 8, Name = "Color" };

        _jacket.SyncRevision++;
        await RunAsync();
        _warnings.Should().ContainSingle(line => line.Contains("2 of its 2 variant(s) cannot be ordered with Size"), "Size is the one Odoo no longer has");

        // the old option and its combinations deleted in nop; nothing changes in Odoo
        _mappings.RemoveAll(m => m.Id == 200);
        _combinations.RemoveAll(c => c.AttributesXml.Contains("ID=\"200\""));
        _warnings.Clear();
        (await RunAsync()).Updated.Should().Be(1);

        _attributes[OrderableKey].Should().Be("402,403");
        _warnings.Should().BeEmpty();
        (await RunAsync()).Skipped.Should().Be(1);
    }

    [Test]
    public async Task A_variant_is_sold_with_the_first_of_several_combinations_that_have_its_options()
    {
        await RunAsync();
        // S deleted in Odoo and created again under a version that did not take the old combination over
        _combinations.Add(new ProductAttributeCombination { Id = 402, ProductId = 1052, AttributesXml = _combinations[1].AttributesXml, ManufacturerPartNumber = "ODOO_430", Sku = "SJ-430" });
        SetVariants(_variants[0], Variant(430, 91));

        await RunAsync();

        _attributes[OrderableKey].Should().Be("400,401", "nop finds 401 for that choice, never 402");
        _combinations[1].ManufacturerPartNumber.Should().Be("ODOO_430", "the order is sent for the variant Odoo has");
    }

    [Test]
    public async Task Two_variants_that_look_the_same_in_nop_are_sold_as_the_one_that_is_left()
    {
        // they differ by an option hidden in Odoo
        SetVariants(Variant(420, 92), Variant(421, 92));
        await RunAsync();
        _attributes[OrderableKey].Should().Be("400,401");
        var both = _variants.ToArray();

        SetVariants(both[1]);
        await RunAsync();
        _attributes[OrderableKey].Should().Be("400");
        _combinations[0].ManufacturerPartNumber.Should().Be("ODOO_421");

        SetVariants(both);
        await RunAsync();
        _combinations.Should().HaveCount(2);
        _attributes[OrderableKey].Should().Be("400,401");
    }

    [TestCase(true, TestName = "An_option_of_nops_own_that_is_required_is_reported")]
    [TestCase(false, TestName = "An_option_of_nops_own_that_is_optional_is_reported")]
    public async Task OwnOption(bool required)
    {
        await RunAsync();
        _mappings.Add(new ProductAttributeMapping { Id = 201, ProductId = 1052, ProductAttributeId = 101, IsRequired = required, AttributeControlType = AttributeControlType.DropdownList });
        _mappings.Add(new ProductAttributeMapping { Id = 202, ProductId = 1052, ProductAttributeId = 102, IsRequired = true, AttributeControlType = AttributeControlType.Checkboxes });

        _jacket.SyncRevision++;
        await RunAsync();

        _warnings.Should().ContainSingle(line => line.Contains("2 of its 2 variant(s) cannot be ordered with Color, which"));
        _combinations.Should().HaveCount(2);
    }

    [Test]
    public async Task An_option_of_nops_own_on_a_product_without_options_in_Odoo_is_left_alone()
    {
        // the only option it has is hidden in Odoo
        _options.RemoveAll(o => o.Attribute.Name == "Size");
        _options.Add(new ProductTemplateAttributeValueResponse { Id = 60, Name = "Matt", PtavActive = true, Attribute = new Many2One { Id = 11, Name = "Print name" } });
        _options.Add(new ProductTemplateAttributeValueResponse { Id = 80, Name = "Navy", PtavActive = true, Attribute = new Many2One { Id = 8, Name = "Color" } });
        SetVariants(new ProductVariantResponse { Id = 440, Active = true, LstPrice = 91.52, ProductTemplateAttributeValueIds = [60] });
        _mappings.Clear();
        _mappings.Add(new ProductAttributeMapping { Id = 205, ProductId = 1052, ProductAttributeId = 105, IsRequired = true, AttributeControlType = AttributeControlType.DropdownList });

        await RunAsync();

        _attributes[OrderableKey].Should().Be("400");
        _warnings.Should().NotContain(line => line.Contains("cannot be ordered"), "the variant is the product itself, whatever is chosen");
        (await RunAsync()).Skipped.Should().Be(1);
    }

    [Test]
    public async Task Sizes_hidden_in_Odoo_and_still_in_nop_are_reported()
    {
        await RunAsync();
        // the product has one variant now, and an option nop does not show
        _options.RemoveAll(o => o.Attribute.Name == "Size");
        _options.Add(new ProductTemplateAttributeValueResponse { Id = 80, Name = "Navy", PtavActive = true, Attribute = new Many2One { Id = 8, Name = "Color" } });
        SetVariants(new ProductVariantResponse { Id = 440, Active = true, LstPrice = 91.52, ProductTemplateAttributeValueIds = [60] });

        await RunAsync();

        _warnings.Should().Contain(line => line.Contains("1 of its 1 variant(s) cannot be ordered with Size"), "every size is one of an old variant");
    }

    [Test]
    public async Task An_archived_variant_that_shares_its_code_with_one_still_sold_is_named()
    {
        SetVariants(Variant(420, 92), Variant(421, 91));
        _variants[1].DefaultCode = _variants[0].DefaultCode;
        await RunAsync();

        SetVariants(_variants[0]);
        await RunAsync();

        _information.Should().Contain(line => line.Contains("no longer: SJ-420"));
    }

    [Test]
    public async Task A_product_with_every_variant_archived_is_not_told_to_delete_its_options()
    {
        await RunAsync();
        SetVariants();

        await RunAsync();

        _attributes[OrderableKey].Should().Be("none");
        _warnings.Should().BeEmpty();
    }

    [Test]
    public async Task An_option_hidden_in_Odoo_is_logged_when_the_variant_is_new_and_not_at_every_sync()
    {
        _variants[0].ProductTemplateAttributeValueIds.Add(60);
        await RunAsync();
        _warnings.Should().ContainSingle(line => line.Contains("PTAV 60"));

        _jacket.SyncRevision++;
        await RunAsync();
        _warnings.Should().ContainSingle();
    }

    private async Task AddColourAsync()
    {
        _options.Add(new ProductTemplateAttributeValueResponse { Id = 80, Name = "Navy", PtavActive = true, Attribute = new Many2One { Id = 8, Name = "Color" } });
        foreach (var variant in _variants)
            variant.ProductTemplateAttributeValueIds.Add(80);

        _jacket.SyncRevision++;
        await RunAsync();
    }

    private async Task RemoveColourAsync()
    {
        _options.RemoveAll(o => o.Id == 80);
        foreach (var variant in _variants)
            variant.ProductTemplateAttributeValueIds.Remove(80);

        _jacket.SyncRevision++;
        await RunAsync();
    }

    [Test]
    public async Task Options_of_nops_own_are_left_alone()
    {
        SyncedBefore();
        _options.RemoveAll(o => o.Attribute.Name == "Size");
        _jacket.AttributeLineIds = [];
        SetVariants(new ProductVariantResponse { Id = 440, Active = true, LstPrice = 91.52, ProductTemplateAttributeValueIds = [] });
        _combinations[0].ManufacturerPartNumber = null;

        await RunAsync();

        _attributes.Should().NotContainKey(OrderableKey);
        _warnings.Should().BeEmpty();
    }

    [Test]
    public async Task A_sync_that_cannot_read_the_variants_changes_nothing()
    {
        await RunAsync();
        SetVariants(_variants[0]);
        _variantsFail = true;
        await RunAsync();
        _attributes[OrderableKey].Should().Be("400,401");

        _variantsFail = false;
        await RunAsync();
        _attributes[OrderableKey].Should().Be("400");
    }

    [Test]
    public async Task A_product_synced_by_an_earlier_version_gets_its_list()
    {
        SyncedBefore();
        SetVariants(_variants[0]);

        await RunAsync();

        _attributes[OrderableKey].Should().Be("400");
    }
}
