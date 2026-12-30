using AwesomeAssertions;
using Nop.Core.Domain.Catalog;
using Nop.Plugin.Integration.Odoo.Models.Responses;
using Nop.Plugin.Integration.Odoo.Services;
using NUnit.Framework;

namespace CW.Tests.Integration.Odoo;

/// <summary>
/// A product follows its category in Odoo: it joins the new one and leaves the one the sync gave it before. The categories an
/// admin added stay.
/// </summary>
[TestFixture]
public class ProductSyncCategoryTests : ProductSyncRunTestsBase
{
    private const string Synced = "17|2026-11-30 01:50:16|tax 10% ex>inc category 6|1 variants DB55DA3FC309";
    private const string RecordKey = "Odoo.Category";
    private static readonly ProductSyncResult Skipped = new(0, 0, 1);

    private int _changes;

    [SetUp]
    public void Category()
    {
        _changes = 0;
        _jacket.CategId = new Many2One { Id = 12, Name = "Jackets" };
    }

    /// <summary>Changes the product's category in Odoo, which also moves its write date</summary>
    private void MoveInOdoo(string? category)
    {
        _jacket.CategId = category == null ? null! : new Many2One { Id = 13 + _changes, Name = category };
        _jacket.WriteDate = $"2026-12-01 10:00:0{++_changes}";
    }

    /// <summary>Renames the product's category in Odoo: the product itself does not change there</summary>
    private void RenameInOdoo(string category) => _jacket.CategId = new Many2One { Id = _jacket.CategId.Id, Name = category };

    private void AddByHand(string category)
    {
        var id = 80 + _categories.Count;
        _categories.Add(new Category { Id = id, Name = category });
        _productCategories.Add(new ProductCategory { ProductId = 1052, CategoryId = id });
    }

    /// <summary>The names of the categories the product is in</summary>
    private IEnumerable<string> ProductIsIn() => _productCategories.Select(m => _categories.Single(c => c.Id == m.CategoryId).Name);

    [Test]
    public async Task A_product_moved_in_odoo_leaves_its_old_category()
    {
        await RunAsync();
        ProductIsIn().Should().Equal("Jackets");

        MoveInOdoo("Coats");
        (await RunAsync()).Updated.Should().Be(1);

        ProductIsIn().Should().Equal("Coats");
        _information.Should().ContainSingle(line => line.Contains("Removed product") && line.Contains("'Jackets'"));
        _categories.Should().HaveCount(2, "the category itself stays in nop");
        (await RunAsync()).Should().Be(Skipped);
    }

    [Test]
    public async Task A_product_moved_twice_and_back_is_only_where_odoo_says()
    {
        foreach (var category in new[] { "Coats", "Rainwear", "Jackets" })
        {
            await RunAsync();
            MoveInOdoo(category);
        }

        await RunAsync();

        ProductIsIn().Should().Equal("Jackets");
        _categories.Should().HaveCount(3);
    }

    [Test]
    public async Task A_category_added_by_hand_stays()
    {
        await RunAsync();
        AddByHand("Sale");

        MoveInOdoo("Coats");
        await RunAsync();

        ProductIsIn().Should().BeEquivalentTo("Sale", "Coats");
    }

    [Test]
    public async Task A_product_moved_to_a_category_it_was_put_in_by_hand_leaves_the_old_one()
    {
        await RunAsync();
        AddByHand("Coats");

        MoveInOdoo("Coats");
        await RunAsync();
        ProductIsIn().Should().Equal("Coats");

        // From then on it is the category Odoo gave it
        MoveInOdoo("Rainwear");
        await RunAsync();
        ProductIsIn().Should().Equal("Rainwear");
    }

    [Test]
    public async Task A_product_synced_before_gets_its_record_without_a_full_sync()
    {
        SyncedBefore().TaxCategoryId = 6;
        _attributes[MarkerKey] = Synced;
        AddByHand("Jackets");
        AddByHand("Sale");

        (await RunAsync()).Should().Be(Skipped);
        _attributes[RecordKey].Should().Be("80|Jackets");
        _productUpdates.Should().Be(0);

        MoveInOdoo("Coats");
        await RunAsync();
        ProductIsIn().Should().BeEquivalentTo("Sale", "Coats");
    }

    [Test]
    public async Task A_product_with_no_record_that_was_moved_keeps_the_old_category()
    {
        SyncedBefore();
        AddByHand("Jackets");
        MoveInOdoo("Coats");

        await RunAsync();

        ProductIsIn().Should().BeEquivalentTo(["Jackets", "Coats"], "nobody can tell whether an admin added it");
    }

    [Test]
    public async Task A_category_renamed_in_odoo_takes_its_unchanged_products_along()
    {
        await RunAsync();

        RenameInOdoo("Outdoor / Jackets");
        (await RunAsync()).Should().Be(new ProductSyncResult(0, 1, 0));

        ProductIsIn().Should().Equal("Outdoor / Jackets");
        _information.Should().ContainSingle(line => line.Contains("its category brought up to date"));
        (await RunAsync()).Should().Be(Skipped);
    }

    [Test]
    public async Task A_renamed_category_that_differs_only_in_capital_letters_moves_nothing()
    {
        await RunAsync();

        RenameInOdoo("JACKETS");
        (await RunAsync()).Should().Be(Skipped);

        ProductIsIn().Should().Equal("Jackets");
        _attributes[RecordKey].Should().Be("30|JACKETS", "the next run has nothing to look up");
    }

    [Test]
    public async Task A_product_whose_category_is_taken_away_in_odoo_leaves_it()
    {
        await RunAsync();
        AddByHand("Sale");

        MoveInOdoo(null);
        await RunAsync();
        ProductIsIn().Should().Equal("Sale");
        (await RunAsync()).Should().Be(Skipped);

        MoveInOdoo("Jackets");
        await RunAsync();
        ProductIsIn().Should().BeEquivalentTo("Sale", "Jackets");
    }

    [Test]
    public async Task A_category_added_by_hand_after_odoo_took_it_away_stays()
    {
        await RunAsync();
        MoveInOdoo(null);
        await RunAsync();
        _productCategories.Should().BeEmpty();

        _productCategories.Add(new ProductCategory { ProductId = 1052, CategoryId = 30 });
        MoveInOdoo(null);
        await RunAsync();

        ProductIsIn().Should().Equal("Jackets");
    }

    [Test]
    public async Task A_category_with_no_name_in_odoo_changes_nothing()
    {
        await RunAsync();

        MoveInOdoo(" ");
        await RunAsync();

        ProductIsIn().Should().Equal("Jackets");
        _attributes[RecordKey].Should().Be("30|Jackets");
    }

    [Test]
    public async Task A_product_that_could_not_leave_its_old_category_leaves_it_at_the_next_run()
    {
        await RunAsync();
        MoveInOdoo("Coats");

        _categoryRemovalsFail = true;
        await RunAsync();
        ProductIsIn().Should().BeEquivalentTo("Jackets", "Coats");
        _attributes[RecordKey].Should().Be("30|Jackets");
        _errors.Should().ContainSingle().Which.Should().Contain("category").And.Contain("tried again at the next sync");

        _categoryRemovalsFail = false;
        (await RunAsync()).Updated.Should().Be(1);
        ProductIsIn().Should().Equal("Coats");
        (await RunAsync()).Should().Be(Skipped);
    }

    [Test]
    public async Task A_product_that_could_not_join_the_new_category_keeps_the_old_one()
    {
        await RunAsync();
        MoveInOdoo("Coats");

        _categoriesFail = true;
        await RunAsync();
        ProductIsIn().Should().Equal("Jackets");

        _categoriesFail = false;
        await RunAsync();
        ProductIsIn().Should().Equal("Coats");
    }

    [Test]
    public async Task A_renamed_category_that_could_not_be_saved_is_tried_again()
    {
        await RunAsync();
        RenameInOdoo("Coats");

        _categoriesFail = true;
        (await RunAsync()).Should().Be(Skipped);
        ProductIsIn().Should().Equal("Jackets");

        _categoriesFail = false;
        (await RunAsync()).Updated.Should().Be(1);
        ProductIsIn().Should().Equal("Coats");
    }

    [Test]
    public async Task A_renamed_category_without_its_web_address_gets_it_at_the_next_run()
    {
        await RunAsync();
        RenameInOdoo("Coats");

        _urlsFail = true;
        (await RunAsync()).Updated.Should().Be(1);
        ProductIsIn().Should().Equal("Coats");
        _urls.Should().NotContainKey("Category 31");

        _urlsFail = false;
        (await RunAsync()).Should().Be(Skipped);
        _urls["Category 31"].Should().Be("coats");
        _attributes[RecordKey].Should().Be("31|Coats");
    }

    [Test]
    public async Task A_category_removed_by_hand_is_not_put_back_while_the_product_is_unchanged()
    {
        await RunAsync();
        _productCategories.Clear();

        (await RunAsync()).Should().Be(Skipped);

        _productCategories.Should().BeEmpty();
    }

    [Test]
    public async Task A_category_name_may_hold_the_character_that_parts_the_record()
    {
        _jacket.CategId.Name = "Jackets | Coats";
        await RunAsync();
        _attributes[RecordKey].Should().Be("30|Jackets | Coats");

        _information.Clear();
        (await RunAsync()).Should().Be(Skipped);
        _information.Should().NotContain(line => line.Contains("already mapped"), "the record is read whole, so there is nothing to look up");

        MoveInOdoo("Rainwear");
        await RunAsync();
        ProductIsIn().Should().Equal("Rainwear");
    }

    [Test]
    public async Task A_product_published_again_also_follows_a_renamed_category()
    {
        await RunAsync();
        _products.Single().Published = false;
        RenameInOdoo("Coats");

        (await RunAsync()).Should().Be(new ProductSyncResult(0, 1, 0));

        _products.Single().Published.Should().BeTrue();
        ProductIsIn().Should().Equal("Coats");
    }

    [Test]
    public async Task Of_two_categories_with_the_same_name_a_product_keeps_the_one_it_is_in()
    {
        await RunAsync();
        _categories.Insert(0, new Category { Id = 90, Name = "Jackets" });

        _jacket.WriteDate = "2026-12-02 10:00:00";
        await RunAsync();

        _productCategories.Should().ContainSingle().Which.CategoryId.Should().Be(30);
        _information.Should().NotContain(line => line.Contains("Removed product"));
    }

    [Test]
    public async Task A_product_that_could_not_leave_a_renamed_category_is_not_reported_as_brought_up_to_date()
    {
        await RunAsync();
        RenameInOdoo("Coats");

        _categoryRemovalsFail = true;
        await RunAsync();
        ProductIsIn().Should().BeEquivalentTo("Jackets", "Coats");
        _errors.Should().ContainSingle().Which.Should().Contain("tried again at the next sync");
        _information.Should().NotContain(line => line.Contains("brought up to date"));

        _categoryRemovalsFail = false;
        (await RunAsync()).Updated.Should().Be(1);
        ProductIsIn().Should().Equal("Coats");
    }

    [Test]
    public async Task A_category_deleted_in_odoo_loses_its_unchanged_products()
    {
        await RunAsync();
        AddByHand("Sale");

        // Odoo empties the field without changing the product
        _jacket.CategId = null;
        (await RunAsync()).Updated.Should().Be(1);

        ProductIsIn().Should().Equal("Sale");
        (await RunAsync()).Should().Be(Skipped);
    }

    [Test]
    public async Task A_category_deleted_in_odoo_before_its_web_address_was_saved_loses_the_product_too()
    {
        await RunAsync();
        RenameInOdoo("Coats");
        _urlsFail = true;
        await RunAsync();
        _urlsFail = false;

        _jacket.CategId = null;
        await RunAsync();

        ProductIsIn().Should().BeEmpty();
    }

    [TestCase("rubbish")]
    [TestCase("x|Jackets")]
    public async Task A_record_that_cannot_be_read_is_written_again(string stored)
    {
        await RunAsync();
        _attributes[RecordKey] = stored;

        (await RunAsync()).Should().Be(Skipped);

        _errors.Should().BeEmpty();
        _attributes[RecordKey].Should().Be("30|Jackets");
    }

    [Test]
    public async Task The_print_name_and_the_category_are_reported_together()
    {
        _settings.PrintNameProductAttributeId = 101;
        await RunAsync();
        RenameInOdoo("Coats");
        _jacket.PrintName = "optional";

        (await RunAsync()).Updated.Should().Be(1);

        _information.Should().ContainSingle(line => line.Contains("its print name attribute and category brought up to date"));
    }
}
