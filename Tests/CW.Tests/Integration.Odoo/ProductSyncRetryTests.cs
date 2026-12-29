using AwesomeAssertions;
using Nop.Core.Domain.Catalog;
using Nop.Plugin.Integration.Odoo.Models.Responses;
using Nop.Plugin.Integration.Odoo.Services;
using NUnit.Framework;

namespace CW.Tests.Integration.Odoo;

/// <summary>
/// A product counts as synced only when its main image and its category are done too: a failure is tried again at the next
/// run, and what a new try cannot change is not. Also which nop category a product gets.
/// </summary>
[TestFixture]
public class ProductSyncRetryTests : ProductSyncRunTestsBase
{
    private const string Synced = "17|2026-11-30 01:50:16|tax 10% ex>inc category 6|1 variants DB55DA3FC309";

    [SetUp]
    public void ImageAndCategory()
    {
        _jacket.Image1920 = Convert.ToBase64String([0x89, 0x50, 0x4E, 0x47, 1, 2, 3]);
        _jacket.CategId = new Many2One { Id = 12, Name = "Jackets" };
    }

    [TestCase(true)]
    [TestCase(false)]
    public async Task A_main_image_that_could_not_be_saved_is_tried_again(bool isNew)
    {
        if (!isNew)
            SyncedBefore();

        _picturesFail = true;
        await RunAsync();
        _pictures.Should().BeEmpty();
        _attributes.GetValueOrDefault(MarkerKey).Should().NotBe(Synced);
        _warnings.Should().ContainSingle(line => line.Contains("main image") && line.Contains("tried again at the next sync"));

        _picturesFail = false;
        (await RunAsync()).Updated.Should().Be(1);
        _pictures.Should().ContainSingle();
        _attributes[MarkerKey].Should().Be(Synced);

        (await RunAsync()).Should().Be(new ProductSyncResult(0, 0, 1));
        _pictures.Should().ContainSingle();
    }

    [TestCase(true)]
    [TestCase(false)]
    public async Task An_image_nop_cannot_read_does_not_sync_the_product_on_every_run(bool isNew)
    {
        if (!isNew)
            SyncedBefore();

        _imageUnreadable = true;
        await RunAsync();

        _pictures.Should().BeEmpty();
        _attributes[MarkerKey].Should().Be(Synced);
        _warnings.Should().ContainSingle(line => line.Contains("not an image nop can read") && line.Contains("Summit Jacket"));
        (await RunAsync()).Should().Be(new ProductSyncResult(0, 0, 1));
    }

    [Test]
    public async Task An_image_that_is_not_base64_counts_as_one_nop_cannot_read()
    {
        _jacket.Image1920 = "not base64!";

        await RunAsync();

        _attributes[MarkerKey].Should().Be(Synced);
        _warnings.Should().ContainSingle(line => line.Contains("not an image nop can read"));
    }

    [Test]
    public async Task A_picture_the_product_has_in_nop_is_kept()
    {
        SyncedBefore();
        _pictures.Add(new ProductPicture { ProductId = 1052, PictureId = 9 });
        _picturesFail = true;

        await RunAsync();

        _pictures.Should().ContainSingle().Which.PictureId.Should().Be(9);
        _attributes[MarkerKey].Should().Be(Synced, "nothing had to be saved");
    }

    [TestCase(true)]
    [TestCase(false)]
    public async Task A_category_that_could_not_be_saved_is_tried_again(bool isNew)
    {
        if (!isNew)
            SyncedBefore();

        _categoriesFail = true;
        await RunAsync();
        _attributes.GetValueOrDefault(MarkerKey).Should().NotBe(Synced);
        _errors.Should().ContainSingle().Which.Should().Contain("category").And.Contain("tried again at the next sync");

        _categoriesFail = false;
        (await RunAsync()).Updated.Should().Be(1);
        _productCategories.Should().ContainSingle();
        _categories.Should().ContainSingle("the category of the first run is found again");
        _attributes[MarkerKey].Should().Be(Synced);

        (await RunAsync()).Should().Be(new ProductSyncResult(0, 0, 1));
    }

    [TestCase(false)]
    [TestCase(true)]
    public async Task A_product_with_no_image_and_no_category_in_odoo_is_synced(bool namelessCategory)
    {
        _jacket.Image1920 = null;
        _jacket.CategId = namelessCategory ? new Many2One { Id = 12, Name = " " } : null;

        await RunAsync();

        _attributes[MarkerKey].Should().Be(Synced);
        _pictures.Should().BeEmpty();
        _categories.Should().BeEmpty();
    }

    [Test]
    public async Task A_category_whose_name_only_contains_the_odoo_name_is_not_taken()
    {
        _categories.Add(new Category { Id = 8, Name = "Rain jackets" });

        await RunAsync();

        _categories.Should().HaveCount(2);
        _productCategories.Should().ContainSingle().Which.CategoryId.Should().Be(_categories.Single(c => c.Name == "Jackets").Id);
    }

    [Test]
    public async Task The_category_with_the_same_name_is_taken_wherever_nop_lists_it()
    {
        _categories.Add(new Category { Id = 8, Name = "Rain jackets" });
        _categories.Add(new Category { Id = 9, Name = "jackets " });

        await RunAsync();

        _categories.Should().HaveCount(2);
        _productCategories.Should().ContainSingle().Which.CategoryId.Should().Be(9);
    }

    [Test]
    public async Task The_image_nop_has_checked_is_the_one_saved()
    {
        await RunAsync();

        _savedImages.Should().ContainSingle();
        _savedImages[0].Image.Should().Equal(CheckedImage);
        _savedImages[0].Validate.Should().BeFalse("it was checked already");
    }

    [Test]
    public async Task A_picture_saved_but_not_given_to_the_product_is_tried_again()
    {
        _productPicturesFail = true;
        await RunAsync();
        _attributes.Should().NotContainKey(MarkerKey);

        _productPicturesFail = false;
        await RunAsync();
        _pictures.Should().ContainSingle();
        _attributes[MarkerKey].Should().Be(Synced);
    }

    [Test]
    public async Task A_product_created_without_its_web_address_gets_it_at_the_next_run()
    {
        _jacket.CategId = null;
        _urlsFail = true;
        await RunAsync();
        _products.Should().ContainSingle();
        _attributes.Should().NotContainKey(MarkerKey);

        _urlsFail = false;
        await RunAsync();
        _products.Should().ContainSingle();
        _urls["Product 1052"].Should().Be("summit-jacket");
        _attributes[MarkerKey].Should().Be(Synced);
    }

    [Test]
    public async Task A_category_created_without_its_web_address_gets_it_at_the_next_run()
    {
        SyncedBefore();
        _urls["Product 1052"] = "my-own-address";
        _urlsFail = true;
        await RunAsync();
        _categories.Should().ContainSingle();
        _attributes[MarkerKey].Should().NotBe(Synced);

        _urlsFail = false;
        await RunAsync();
        _categories.Should().ContainSingle();
        _urls.Should().BeEquivalentTo(new Dictionary<string, string> { ["Product 1052"] = "my-own-address", ["Category 30"] = "jackets" });
        _attributes[MarkerKey].Should().Be(Synced);
    }

    [Test]
    public async Task Variants_that_cannot_be_read_leave_those_in_nop_as_they_are()
    {
        SyncedBefore();
        _variantsFail = true;

        await RunAsync();

        _combinations.Should().ContainSingle().Which.OverriddenPrice.Should().Be(96.52m);
        _attributes[MarkerKey].Should().NotBe(Synced);
    }

    [Test]
    public async Task A_web_address_that_cannot_be_saved_stops_no_other_step()
    {
        SyncedBefore();
        _jacket.CategId = null;
        _urlsFail = true;

        await RunAsync();

        _pictures.Should().ContainSingle();
        _combinations.Should().ContainSingle().Which.OverriddenPrice.Should().NotBe(96.52m, "the variant's price is converted");
        _attributes[MarkerKey].Should().NotBe(Synced);
        _errors.Should().ContainSingle().Which.Should().Contain("web address").And.Contain("tried again at the next sync");
    }
}
