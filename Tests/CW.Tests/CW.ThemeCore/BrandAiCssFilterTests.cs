using System.Text.Json;
using System.Text.RegularExpressions;
using AwesomeAssertions;
using Nop.Plugin.CW.ThemeCore.Domain.BrandDesigner;
using Nop.Plugin.CW.ThemeCore.Domain.Layout;
using Nop.Plugin.CW.ThemeCore.Services.BrandDesigner.Ai;
using NUnit.Framework;

namespace CW.Tests.CW.ThemeCore;

/// <summary>
/// The AI is asked to write CSS only for what the theme's catalogue lists; the filter makes it so. Whatever the model
/// writes, only rules for catalogue areas and catalogue tokens reach the admin's review pane.
/// </summary>
[TestFixture]
public class BrandAiCssFilterTests
{
    #region Utilities

    private static readonly BrandAiCatalogue _catalogue = new()
    {
        Tokens = [new() { Name = "--cws-radius" }, new() { Name = "--cws-shadow" }],
        Selectors = [new() { Selector = ".item-box" }, new() { Selector = ".cw-footer" }, new() { Selector = ".button-1" }]
    };

    private static string Apply(string css, out IList<string> dropped) => BrandAiCssFilter.Apply(css, _catalogue, out dropped);

    private static string ThemeFile(params string[] parts) => File.ReadAllText(Path.Combine(
        [TestContext.CurrentContext.TestDirectory, "..", "..", "..", "..", "..", "Presentation", "Nop.Web", "Themes", "CW.Standard", .. parts]));

    #endregion

    #region Kept

    [TestCase(".item-box { border-radius: 16px; }")]
    [TestCase(".item-box:hover { box-shadow: none; }")]
    [TestCase(".cw-footer a { color: #fff; }")]
    [TestCase(".item-box, .cw-footer { margin: 0; }")]
    [TestCase(".item-box .button-1 { padding: 4px; }")]
    [TestCase("div.item-box > h2 { margin: 0; }")]
    public void A_rule_for_catalogue_areas_is_kept(string css)
    {
        var kept = Apply(css, out var dropped);

        kept.Should().NotBeEmpty();
        dropped.Should().BeEmpty();
    }

    [Test]
    public void Root_keeps_catalogue_tokens_and_loses_everything_else()
    {
        var kept = Apply(":root { --cws-radius: 16px; --other: 1px; color: red; --cws-shadow: none }", out var dropped);

        kept.Should().Be(":root { --cws-radius: 16px; --cws-shadow: none; }");
        dropped.Should().BeEmpty();
    }

    [Test]
    public void Media_is_looked_into()
    {
        var kept = Apply("@media (max-width: 600px) { .item-box { margin: 0; } .evil { margin: 0; } }", out var dropped);

        kept.Should().Contain("@media (max-width: 600px)").And.Contain(".item-box { margin: 0; }").And.NotContain("evil");
        dropped.Should().Equal(".evil");
    }

    [Test]
    public void Comments_are_removed()
    {
        Apply("/* .evil { } */ .item-box { margin: 0; }", out _).Should().Be(".item-box { margin: 0; }");
    }

    #endregion

    #region Dropped

    [TestCase(".product-grid { margin: 0; }")]
    [TestCase(".item-box .picture { margin: 0; }")]
    [TestCase(".item-box, .evil { margin: 0; }")]
    [TestCase("#nav-menu { display: none; }")]
    [TestCase(".item-box#x { display: none; }")]
    [TestCase("body { display: none; }")]
    [TestCase("* { display: none; }")]
    [TestCase("a { color: red; }")]
    [TestCase("[class*=item] { display: none; }")]
    [TestCase(".item-box[data-x] { display: none; }")]
    [TestCase(@".\65 vil { display: none; }")]
    [TestCase(@".item-box .\65 vil { display: none; }")]
    [TestCase("@font-face { font-family: x; }")]
    [TestCase("@keyframes spin { from { top: 0; } to { top: 1px; } }")]
    [TestCase("@supports (display: grid) { .item-box { margin: 0; } }")]
    [TestCase("@media screen { @media print { .item-box { margin: 0; } } }")]
    [TestCase("@charset \"utf-8\";")]
    [TestCase(":root { color: red; }")]
    [TestCase("html { --other: 1px; }")]
    public void Anything_outside_the_catalogue_is_dropped_and_reported(string css)
    {
        var kept = Apply(css, out var dropped);

        kept.Should().BeEmpty();
        dropped.Should().NotBeEmpty();
    }

    [Test]
    public void A_dropped_rule_does_not_take_its_neighbours_with_it()
    {
        var kept = Apply(".evil { a: b; } .item-box { margin: 0; } #x { c: d; }", out var dropped);

        kept.Should().Be(".item-box { margin: 0; }");
        dropped.Should().Equal(".evil", "#x");
    }

    [Test]
    public void A_brace_inside_quotes_does_not_end_a_rule()
    {
        var kept = Apply(".item-box::after { content: \"}\"; } .evil { a: b; }", out var dropped);

        kept.Should().Be(".item-box::after { content: \"}\"; }");
        dropped.Should().Equal(".evil");
    }

    [Test]
    public void An_unclosed_rule_cannot_smuggle_text_out()
    {
        Apply(".evil { a: b; .item-box { margin: 0; }", out var dropped).Should().BeEmpty();
        dropped.Should().NotBeEmpty();
    }

    [TestCase(null)]
    [TestCase("")]
    [TestCase("   ")]
    public void No_css_is_no_css(string? css)
    {
        Apply(css!, out var dropped).Should().BeEmpty();
        dropped.Should().BeEmpty();
    }

    [Test]
    public void No_catalogue_keeps_nothing()
    {
        BrandAiCssFilter.Apply(".item-box { margin: 0; }", null!, out _).Should().BeEmpty();
    }

    #endregion

    #region The CW.Standard catalogue

    [Test]
    public void The_theme_catalogue_names_only_what_the_theme_has()
    {
        //a catalogue entry the stylesheets no longer know is an area the AI would style to no effect
        var manifest = JsonSerializer.Deserialize<ThemeLayoutManifest>(ThemeFile("cw-theme.json"),
            new JsonSerializerOptions { PropertyNameCaseInsensitive = true })!;
        var brand = ThemeFile("Content", "css", "cw-brand.css");
        var styles = brand + ThemeFile("Content", "css", "styles.css");

        var catalogue = manifest.AiCatalogue;
        catalogue.Should().NotBeNull();
        catalogue.Tokens.Should().NotBeEmpty();
        catalogue.Selectors.Should().NotBeEmpty();

        catalogue.Tokens.Where(token => !brand.Contains($"var({token.Name}")).Select(token => token.Name).Should().BeEmpty();
        catalogue.Selectors.Where(area => !Regex.IsMatch(area.Selector, @"^\.[\w-]+$")).Select(area => area.Selector).Should().BeEmpty();
        catalogue.Selectors.Where(area => !Regex.IsMatch(styles, Regex.Escape(area.Selector) + @"(?![\w-])")).Select(area => area.Selector).Should().BeEmpty();
        catalogue.Tokens.Concat<object>(catalogue.Selectors).Should().OnlyHaveUniqueItems();
        catalogue.Tokens.Select(token => token.Description).Concat(catalogue.Selectors.Select(area => area.Description))
            .Should().AllSatisfy(description => description.Should().NotBeNullOrWhiteSpace());
    }

    #endregion
}
