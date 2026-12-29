using AwesomeAssertions;
using Nop.Core.Domain.Catalog;
using Nop.Plugin.Integration.Odoo.Models.Responses;
using Nop.Plugin.Integration.Odoo.Services;
using NUnit.Framework;

namespace CW.Tests.Integration.Odoo;

/// <summary>
/// Which picture the variants and the colours of a synced product get, and what the product's gallery holds: each different
/// image once, the main one first.
/// </summary>
[TestFixture]
public class ProductSyncVariantPictureTests : ProductSyncRunTestsBase
{
    private const string Synced = "17|2026-11-30 01:50:16|tax 10% ex>inc category 6|4 variants 08B9A6894B71";
    private const int Small = 90, Large = 91, Navy = 80, White = 81;

    private static readonly string NavyImage = Convert.ToBase64String([1, 1, 1]);
    private static readonly string WhiteImage = Convert.ToBase64String([2, 2, 2]);
    private static readonly string CreamImage = Convert.ToBase64String([4, 4, 4]);
    private const string MainImageKey = "Odoo.MainImageFingerprint";

    /// <summary>A jacket in navy and white, sizes S and L. Its main image is the navy one.</summary>
    [SetUp]
    public void NavyAndWhite()
    {
        _jacket.Image1920 = NavyImage;
        _options =
        [
            Option(Small, "S", 9, "Size"), Option(Large, "L", 9, "Size"),
            Option(Navy, "Navy", 8, "Color"), Option(White, "White", 8, "Color")
        ];
        _variants =
        [
            Variant(420, Navy, Small, NavyImage), Variant(421, Navy, Large, NavyImage),
            Variant(422, White, Small, WhiteImage), Variant(423, White, Large, WhiteImage)
        ];
        _jacket.ProductVariantIds = [420, 421, 422, 423];
        _jacket.ProductVariantCount = 4;
    }

    [Test]
    public async Task Each_different_image_is_in_the_gallery_once_and_every_variant_shows_its_own()
    {
        await RunAsync();

        _pictures.Select(p => p.PictureId).Should().Equal(71, 72);
        _pictures.Select(p => p.DisplayOrder).Should().Equal(0, 1);
        PictureOf(420, 421).Should().Equal(71, 71);
        PictureOf(422, 423).Should().Equal(72, 72);
        _attributes[MarkerKey].Should().Be(Synced);
    }

    [Test]
    public async Task A_picture_is_named_after_the_options_its_variants_share()
    {
        await RunAsync();

        _pictureNames.Should().Equal("Summit Jacket", "Summit Jacket, White");
    }

    [Test]
    public async Task A_variant_without_an_image_of_its_own_shows_the_main_picture()
    {
        _variants[0].ImageVariant1920 = _variants[1].ImageVariant1920 = null;

        await RunAsync();

        _pictures.Should().HaveCount(2);
        PictureOf(420, 421).Should().Equal(71, 71);
        PictureOf(422, 423).Should().Equal(72, 72);
    }

    [TestCase(true)]
    [TestCase(false)]
    public async Task Variants_that_all_look_like_the_product_need_no_picture_of_their_own(bool ownImage)
    {
        foreach (var variant in _variants)
            variant.ImageVariant1920 = ownImage ? NavyImage : null;

        await RunAsync();

        _pictures.Should().ContainSingle();
        _combinationPictures.Should().BeEmpty();
        _valuePictures.Should().BeEmpty();
        _attributes[MarkerKey].Should().Be(Synced);
    }

    [Test]
    public async Task A_product_synced_before_gets_its_variants_pictures()
    {
        SyncedWithoutVariantPictures();

        await RunAsync();

        _pictures.Select(p => p.PictureId).Should().Equal(9, 71);
        PictureOf(420, 421).Should().Equal(9, 9);
        PictureOf(422, 423).Should().Equal(71, 71);
        _attributes[MarkerKey].Should().Be(Synced);
    }

    [Test]
    public async Task A_new_size_shows_the_picture_its_colour_has_in_nop()
    {
        await RunAsync();
        _options.Add(Option(93, "XL", 9, "Size"));
        _variants.Add(Variant(424, White, 93, WhiteImage));
        _jacket.SyncRevision++;

        await RunAsync();

        _pictures.Should().HaveCount(2);
        PictureOf(424).Should().Equal(72);
    }

    [Test]
    public async Task A_picture_the_admin_chose_is_kept()
    {
        SyncedWithoutVariantPictures();
        _pictures.Add(new ProductPicture { ProductId = 1052, PictureId = 10, DisplayOrder = 4 });
        _combinationPictures.Add(new ProductAttributeCombinationPicture { ProductAttributeCombinationId = 402, PictureId = 10 });

        await RunAsync();

        _pictures.Select(p => p.PictureId).Should().Equal(9, 10);
        PictureOf(422, 423).Should().Equal(10, 10);
    }

    [Test]
    public async Task A_new_picture_comes_after_those_the_admin_added()
    {
        SyncedWithoutVariantPictures();
        _pictures.Add(new ProductPicture { ProductId = 1052, PictureId = 10, DisplayOrder = 4 });

        await RunAsync();

        _pictures[^1].Should().BeEquivalentTo(new { PictureId = 71, DisplayOrder = 5 });
    }

    [Test]
    public async Task A_run_that_changes_nothing_adds_nothing()
    {
        await RunAsync();
        _jacket.SyncRevision++;

        await RunAsync();

        _pictures.Should().HaveCount(2);
        _combinationPictures.Should().HaveCount(4);
        _valuePictures.Should().HaveCount(2);
        _savedImages.Should().HaveCount(2);
    }

    [Test]
    public async Task A_colour_shows_its_picture_before_a_size_is_chosen()
    {
        await RunAsync();

        PictureOfOption("Navy").Should().Equal(71);
        PictureOfOption("White").Should().Equal(72);
        _valuePictures.Should().HaveCount(2, "a size comes in both colours, so it decides nothing");
    }

    [Test]
    public async Task A_colour_with_more_than_one_image_gets_none()
    {
        _variants[3].ImageVariant1920 = Convert.ToBase64String([3, 3, 3]);

        await RunAsync();

        _pictures.Should().HaveCount(3);
        _valuePictures.Should().BeEmpty();
    }

    [Test]
    public async Task With_one_picture_for_every_variant_no_option_decides_it()
    {
        _options.RemoveAt(3);
        _variants.RemoveRange(2, 2);
        _jacket.Image1920 = WhiteImage;

        await RunAsync();

        _pictures.Should().HaveCount(2);
        PictureOf(420, 421).Should().Equal(72, 72);
        _valuePictures.Should().BeEmpty();
    }

    [Test]
    public async Task A_colour_keeps_the_picture_it_has()
    {
        SyncedWithoutVariantPictures();
        await RunAsync();
        var white = _values.Single(v => v.Name == "White").Id;
        _pictures.Add(new ProductPicture { ProductId = 1052, PictureId = 10, DisplayOrder = 4 });
        _valuePictures.RemoveAll(p => p.ProductAttributeValueId == white);
        _valuePictures.Add(new ProductAttributeValuePicture { ProductAttributeValueId = white, PictureId = 10 });
        _jacket.SyncRevision++;

        await RunAsync();

        PictureOfOption("White").Should().Equal(10);
    }

    [TestCase("links")]
    [TestCase("gallery")]
    public async Task Pictures_that_could_not_be_saved_are_tried_again(string failing)
    {
        SyncedWithoutVariantPictures();
        _combinationPicturesFail = failing == "links";
        _productPicturesFail = failing == "gallery";

        await RunAsync();
        await RunAsync();
        _pictures.Should().ContainSingle("nothing half done shows");
        _attributes[MarkerKey].Should().NotBe(Synced);
        _warnings.Should().HaveCount(2).And.OnlyContain(line => line.Contains("variants' pictures") && line.Contains("tried again at the next sync"));

        _combinationPicturesFail = _productPicturesFail = false;
        await RunAsync();
        _pictures.Should().HaveCount(2);
        PictureOf(420, 421).Should().Equal(9, 9);
        PictureOf(422, 423).Should().Equal(_pictures[1].PictureId, _pictures[1].PictureId);
        _attributes[MarkerKey].Should().Be(Synced);
    }

    [Test]
    public async Task The_main_picture_stays_first_when_it_could_not_be_saved_at_once()
    {
        _mainPictureFails = true;
        await RunAsync();
        await RunAsync();
        _pictures.Should().BeEmpty("the first one would become the product's main picture");
        _warnings.Should().HaveCount(2).And.OnlyContain(line => line.Contains("main image"));

        _mainPictureFails = false;
        await RunAsync();
        _pictureNames.Should().Equal("Summit Jacket", "Summit Jacket, White");
        PictureOf(420, 422).Should().Equal(71, 72);
    }

    [Test]
    public async Task An_image_nop_cannot_read_leaves_the_other_variants_their_pictures()
    {
        _options.Add(Option(82, "Green", 8, "Color"));
        _variants.Insert(0, Variant(424, 82, Small, Convert.ToBase64String(SvgImage)));

        await RunAsync();

        PictureOf(424).Should().BeEmpty();
        PictureOf(420, 422).Should().Equal(71, 72);
        _warnings.Should().ContainSingle(line => line.Contains("Summit Jacket, S, Green") && line.Contains("not an image nop can read"));
        _attributes[MarkerKey].Should().Be(Synced);
    }

    [Test]
    public async Task A_product_with_no_main_image_shows_the_first_variants()
    {
        _jacket.Image1920 = null;

        await RunAsync();

        _pictureNames.Should().Equal("Summit Jacket, Navy", "Summit Jacket, White");
        _pictures.Select(p => p.DisplayOrder).Should().Equal(0, 1);
    }

    [TestCase(false)]
    [TestCase(true)]
    public async Task Without_a_main_image_a_colour_with_no_image_never_shows_another_colours(bool unreadable)
    {
        _jacket.Image1920 = unreadable ? Convert.ToBase64String(SvgImage) : null;
        _variants[0].ImageVariant1920 = _variants[1].ImageVariant1920 = null;

        await RunAsync();
        _jacket.SyncRevision++;
        await RunAsync();

        _pictures.Should().ContainSingle();
        PictureOf(420, 421).Should().BeEmpty();
        PictureOf(422, 423).Should().Equal(71, 71);
        PictureOfOption("Navy").Should().BeEmpty();
    }

    [Test]
    public async Task A_main_picture_deleted_in_nop_comes_back_for_its_variants_and_not_as_another_colours()
    {
        await RunAsync();
        _pictures.RemoveAll(p => p.PictureId == 71);
        _jacket.SyncRevision++;

        await RunAsync();

        _pictures.Select(p => p.PictureId).Should().Equal(72, 73);
        PictureOf(420, 421, 422, 423).Should().Equal(73, 73, 72, 72);
        PictureOfOption("Navy").Should().Equal(73);
    }

    [Test]
    public async Task A_colours_picture_deleted_in_nop_comes_back()
    {
        await RunAsync();
        _pictures.RemoveAll(p => p.PictureId == 72);
        _jacket.SyncRevision++;

        await RunAsync();

        _pictures.Select(p => p.PictureId).Should().Equal(71, 73);
        PictureOf(420, 421, 422, 423).Should().Equal(71, 71, 73, 73);
        PictureOfOption("White").Should().Equal(73);
    }

    [Test]
    public async Task A_colour_photographed_later_gets_its_own_picture_instead_of_the_main_one()
    {
        _options.Add(Option(82, "Cream", 8, "Color"));
        _variants.Add(Variant(424, 82, Small, null));
        await RunAsync();
        PictureOf(424).Should().Equal(71);
        _variants[^1].ImageVariant1920 = Convert.ToBase64String([4, 4, 4]);
        _jacket.SyncRevision++;

        await RunAsync();

        _pictures.Select(p => p.PictureId).Should().Equal(71, 72, 73);
        PictureOf(420, 422, 424).Should().Equal(71, 72, 73);
        PictureOfOption("Cream").Should().Equal(73);
        PictureOfOption("Navy").Should().Equal(71);
    }

    [Test]
    public async Task One_size_an_admin_changed_does_not_decide_for_the_others()
    {
        await RunAsync();
        _pictures.Insert(1, new ProductPicture { ProductId = 1052, PictureId = 10, DisplayOrder = 0 });
        _variants.Add(Variant(424, White, Small, WhiteImage));
        _variants.Add(Variant(425, White, Large, WhiteImage));
        _jacket.SyncRevision++;
        await RunAsync();
        PictureLinkOf(422).PictureId = 10;
        PictureLinkOf(420).PictureId = 72;
        _variants.Add(Variant(426, White, Large, WhiteImage));
        _jacket.SyncRevision++;

        await RunAsync();

        PictureOf(420, 421, 422, 423, 426).Should().Equal(72, 71, 10, 72, 72);
        _pictures.Should().HaveCount(3);
    }

    [Test]
    public async Task A_colours_picture_that_could_not_be_linked_is_tried_again()
    {
        _valuePicturesFail = true;
        await RunAsync();
        _attributes.Should().NotContainKey(MarkerKey);

        _valuePicturesFail = false;
        await RunAsync();
        _pictures.Should().HaveCount(2);
        PictureOfOption("White").Should().Equal(72);
        _attributes[MarkerKey].Should().Be(Synced);
    }

    [Test]
    public async Task An_archived_variants_image_is_not_added()
    {
        _variants.Add(Variant(424, White, Large, Convert.ToBase64String([5, 5, 5])));
        _variants[^1].Active = false;

        await RunAsync();

        _pictures.Should().HaveCount(2);
        PictureOfOption("White").Should().Equal(72);
    }

    [Test]
    public async Task A_photo_the_admin_gave_to_every_variant_stays_and_nothing_is_added()
    {
        await RunAsync();
        AdminAdds(10);
        foreach (var link in _combinationPictures)
            link.PictureId = 10;
        _jacket.SyncRevision++;

        await RunAsync();

        PictureOf(420, 421, 422, 423).Should().Equal(10, 10, 10, 10);
        _pictures.Should().HaveCount(3);
    }

    [Test]
    public async Task A_colour_photographed_later_gets_its_picture_also_when_the_admin_changed_the_other_variants()
    {
        AddCream();
        await RunAsync();
        AdminAdds(10);
        PictureLinkOf(420).PictureId = PictureLinkOf(421).PictureId = 10;
        _variants[^1].ImageVariant1920 = CreamImage;
        _jacket.SyncRevision++;

        await RunAsync();

        PictureOf(420, 421, 424).Should().Equal(10, 10, 73);
    }

    [Test]
    public async Task Colours_photographed_together_all_get_their_picture()
    {
        AddCream();
        await RunAsync();
        _jacket.Image1920.Should().Be(NavyImage);
        _variants[0].ImageVariant1920 = _variants[1].ImageVariant1920 = Convert.ToBase64String([6, 6, 6]);
        _variants[^1].ImageVariant1920 = CreamImage;
        _jacket.SyncRevision++;

        await RunAsync();

        PictureOf(420, 421, 422, 423, 424).Should().Equal(73, 73, 72, 72, 74);
        PictureOfOption("Navy").Should().Equal(73);
        PictureOfOption("Cream").Should().Equal(74);
        _pictures.Select(p => p.PictureId).Should().Equal(71, 72, 73, 74);
    }

    [Test]
    public async Task A_new_colour_that_became_odoos_main_image_does_not_show_the_old_one()
    {
        _variants[0].ImageVariant1920 = _variants[1].ImageVariant1920 = null;
        await RunAsync();
        _options.Add(Option(83, "Red", 8, "Color"));
        _variants.Add(Variant(424, 83, Small, null));
        _jacket.Image1920 = Convert.ToBase64String([7, 7, 7]);
        _jacket.SyncRevision++;

        await RunAsync();
        _jacket.SyncRevision++;
        await RunAsync();

        _pictures.Select(p => p.PictureId).Should().Equal(71, 72, 73);
        PictureOf(420, 421, 422, 423, 424).Should().Equal(71, 71, 72, 72, 73);
        PictureOfOption("Navy").Should().Equal(71);
        PictureOfOption("Red").Should().Equal(73);

        _variants.Add(Variant(425, 83, Large, null));
        _variants[0].ImageVariant1920 = _variants[1].ImageVariant1920 = NavyImage;
        _jacket.SyncRevision++;
        await RunAsync();
        _pictures.Should().HaveCount(3, "the new size shows the red picture, and navy's image is the one its variants show");
        PictureOf(420, 421, 425).Should().Equal(71, 71, 73);
    }

    [Test]
    public async Task An_image_that_was_the_main_one_is_not_added_again()
    {
        _options.RemoveAt(3);
        _variants.RemoveRange(2, 2);
        await RunAsync();
        _options.Add(Option(83, "Red", 8, "Color"));
        _jacket.Image1920 = Convert.ToBase64String([7, 7, 7]);
        _variants.Add(Variant(424, 83, Small, _jacket.Image1920));
        _jacket.SyncRevision++;

        await RunAsync();

        _pictures.Select(p => p.PictureId).Should().Equal(71, 72);
        PictureOf(420, 421, 424).Should().Equal(71, 71, 72);
    }

    /// <summary>The image stored by an earlier version is the one the first picture holds, not the one Odoo has now</summary>
    [TestCase(false)]
    [TestCase(true)]
    public async Task A_main_image_replaced_since_an_earlier_version_gets_a_picture_of_its_own(bool failsAtFirst)
    {
        SyncedWithoutVariantPictures();
        _attributes[MainImageKey] = new string('A', 64);
        _picturesFail = failsAtFirst;
        await RunAsync();
        _picturesFail = false;
        await RunAsync();

        _pictures.Select(p => p.PictureId).Should().Equal(9, 71, 72);
        PictureOf(420, 421, 422, 423).Should().Equal(71, 71, 72, 72);
        _warnings.Should().ContainSingle(line => line.Contains("has changed since NOP last saw it"));
    }

    [Test]
    public async Task A_main_picture_replaced_in_nop_is_the_one_new_variants_show()
    {
        await RunAsync();
        _pictures[0].PictureId = 10;
        _options.Add(Option(93, "XL", 9, "Size"));
        _variants.Add(Variant(424, Navy, 93, NavyImage));
        _jacket.SyncRevision++;

        await RunAsync();

        PictureOf(420, 421, 424).Should().Equal(10, 10, 10);
        _pictures.Should().HaveCount(2);
    }

    [Test]
    public async Task An_archived_colour_gets_no_picture()
    {
        SyncedWithoutVariantPictures();
        AddCream();
        _variants[^1].ImageVariant1920 = CreamImage;
        _variants[2].Active = _variants[3].Active = false;

        await RunAsync();

        _pictureNames.Should().Equal("Summit Jacket, S, Cream");
        PictureOf(422, 423).Should().BeEmpty();
    }

    [Test]
    public async Task An_archived_colours_picture_is_not_given_to_another()
    {
        _jacket.Image1920 = null;
        _variants[0].ImageVariant1920 = _variants[1].ImageVariant1920 = null;
        await RunAsync();
        _options.Add(Option(84, "Black", 8, "Color"));
        _variants.Add(Variant(424, 84, Small, CreamImage));
        _variants[2].Active = _variants[3].Active = false;
        _jacket.SyncRevision++;

        await RunAsync();

        PictureOf(420, 421).Should().BeEmpty();
        PictureOf(424).Should().Equal(72);
    }

    [Test]
    public async Task A_main_image_odoo_gets_later_is_added_for_the_variants_that_look_like_it()
    {
        _jacket.Image1920 = null;
        await RunAsync();
        _jacket.Image1920 = Convert.ToBase64String([7, 7, 7]);
        _jacket.SyncRevision++;
        await RunAsync();
        AddCream();
        _jacket.SyncRevision++;

        await RunAsync();

        PictureOf(420, 422, 424).Should().Equal(71, 72, 73);
    }

    [Test]
    public async Task A_variant_and_a_colour_with_several_pictures_keep_them()
    {
        await RunAsync();
        foreach (var variantId in new[] { 422, 423 })
            _combinationPictures.Add(new ProductAttributeCombinationPicture { Id = 900 + variantId, ProductAttributeCombinationId = PictureLinkOf(variantId).ProductAttributeCombinationId, PictureId = 71 });
        _valuePictures.Add(new ProductAttributeValuePicture { Id = 900, ProductAttributeValueId = _values.Single(v => v.Name == "White").Id, PictureId = 71 });
        _jacket.SyncRevision++;

        await RunAsync();

        PictureOf(422, 423).Should().Equal(72, 71, 72, 71);
        PictureOfOption("White").Should().Equal(72, 71);
        _pictures.Should().HaveCount(2);
    }

    [TestCase("variant")]
    [TestCase("colour")]
    public async Task A_replacement_that_fails_half_way_is_finished_by_the_next_sync(string failing)
    {
        AddCream();
        _variants.Add(Variant(425, 82, Large, null));
        await RunAsync();
        _variants[^1].ImageVariant1920 = _variants[^2].ImageVariant1920 = CreamImage;
        _jacket.SyncRevision++;
        _failingCombinationId = failing == "variant" ? PictureLinkOf(425).ProductAttributeCombinationId : 0;
        _valuePicturesFail = failing == "colour";
        await RunAsync();
        _warnings.Should().ContainSingle(line => line.Contains("tried again at the next sync"));

        _failingCombinationId = 0;
        _valuePicturesFail = false;
        await RunAsync();

        _pictures.Should().HaveCount(3);
        PictureOf(424, 425).Should().Equal(_pictures[2].PictureId, _pictures[2].PictureId);
        PictureOfOption("Cream").Should().Equal(_pictures[2].PictureId);
    }

    private void AddCream()
    {
        _options.Add(Option(82, "Cream", 8, "Color"));
        _variants.Add(Variant(424, 82, Small, null));
    }

    private void AdminAdds(int pictureId) =>
        _pictures.Add(new ProductPicture { ProductId = 1052, PictureId = pictureId, DisplayOrder = 9 });

    private static ProductTemplateAttributeValueResponse Option(int id, string name, int attributeId, string attribute) =>
        new() { Id = id, Name = name, PtavActive = true, Attribute = new Many2One { Id = attributeId, Name = attribute } };

    private static ProductVariantResponse Variant(int id, int colour, int size, string image) =>
        new() { Id = id, Active = true, LstPrice = 96.52, ProductTemplateAttributeValueIds = [size, colour], ImageVariant1920 = image };

    /// <summary>The jacket as an earlier version left it: its variants' pictures saved, and none of them in the gallery</summary>
    private void SyncedWithoutVariantPictures()
    {
        SyncedBefore();
        _combinations.Clear();
        _pictures.Add(new ProductPicture { ProductId = 1052, PictureId = 9 });
        _values.Clear();
        _mappings.Add(new ProductAttributeMapping { Id = 201, ProductId = 1052, ProductAttributeId = 101, AttributeControlType = AttributeControlType.DropdownList });
        foreach (var option in _options)
            _values.Add(new ProductAttributeValue { Id = 300 + _values.Count, ProductAttributeMappingId = option.Attribute.Id == 9 ? 200 : 201, Name = option.Name });

        foreach (var variant in _variants)
        {
            var xml = Xml([.. variant.ProductTemplateAttributeValueIds.Select(id => _values.Single(v => v.Name == _options.Single(o => o.Id == id).Name)).Select(v => (v.ProductAttributeMappingId, v.Id))]);
            _combinations.Add(new ProductAttributeCombination { Id = 400 + _combinations.Count, ProductId = 1052, ManufacturerPartNumber = $"ODOO_{variant.Id}", AttributesXml = xml });
            _combinationPictures.Add(new ProductAttributeCombinationPicture { ProductAttributeCombinationId = _combinations[^1].Id, PictureId = variant.Id });
        }
    }

    private ProductAttributeCombinationPicture PictureLinkOf(int variantId) => _combinationPictures.Single(p =>
        p.ProductAttributeCombinationId == _combinations.Single(c => c.ManufacturerPartNumber == $"ODOO_{variantId}").Id);

    /// <summary>What nop shows for the variants with these Odoo ids</summary>
    private IEnumerable<int> PictureOf(params int[] variantIds) => variantIds.SelectMany(variantId => _combinationPictures
        .Where(p => p.ProductAttributeCombinationId == _combinations.Single(c => c.ManufacturerPartNumber == $"ODOO_{variantId}").Id
            && _pictures.Any(g => g.PictureId == p.PictureId))
        .Select(p => p.PictureId));

    private IEnumerable<int> PictureOfOption(string name) => _valuePictures
        .Where(p => p.ProductAttributeValueId == _values.Single(v => v.Name == name).Id && _pictures.Any(g => g.PictureId == p.PictureId))
        .Select(p => p.PictureId);
}
