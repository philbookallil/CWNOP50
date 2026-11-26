using AwesomeAssertions;
using Moq;
using Nop.Plugin.CW.ThemeCore.Services;
using Nop.Plugin.CW.ThemeCore.Settings;
using Nop.Services.Configuration;
using NUnit.Framework;

namespace CW.Tests.CW.ThemeCore;

/// <summary>
/// The store's accent colours and button radius become one <c>:root{…}</c> block written into every page head. Only
/// hex values are written, so a setting value can never inject CSS into the page.
/// </summary>
[TestFixture]
public class CwThemeCssServiceTests
{
    #region Utilities

    private static Task<string> GenerateAsync(CwThemeSettings settings, int storeId = 1)
    {
        var settingService = new Mock<ISettingService>();
        settingService.Setup(s => s.LoadSettingAsync<CwThemeSettings>(storeId)).ReturnsAsync(settings);

        return new CwThemeCssService(settingService.Object).GenerateRootCssAsync(storeId);
    }

    private static CwThemeSettings AllColours() => new()
    {
        PrimaryColor = "00549f",
        PrimaryTintColor = "eaf4fc",
        SuccessColor = "28a745",
        DangerColor = "dc3545",
        WarningColor = "ffc107",
        DarkColor = "343a40",
        ButtonRadius = 8
    };

    #endregion

    #region Tests

    [Test]
    public async Task Every_valid_colour_and_the_radius_are_written_as_custom_properties()
    {
        var css = await GenerateAsync(AllColours());

        css.Should().Be(":root{--cw-primary:#00549f;--cw-primary-tint:#eaf4fc;--cw-success:#28a745;" +
                        "--cw-danger:#dc3545;--cw-warning:#ffc107;--cw-dark:#343a40;--cw-btn-radius:8px;}");
    }

    [Test]
    public async Task Colour_values_are_trimmed()
    {
        var settings = new CwThemeSettings { PrimaryColor = "  00549f ", ButtonRadius = 0 };

        (await GenerateAsync(settings)).Should().Be(":root{--cw-primary:#00549f;}");
    }

    [TestCase("fff;}body{display:none")]
    [TestCase("#00549f")]
    [TestCase("red")]
    [TestCase("12")]
    [TestCase("123456789")]
    [TestCase("00549g")]
    public async Task A_value_that_is_not_3_to_8_hex_digits_is_left_out(string value)
    {
        var settings = AllColours();
        settings.PrimaryColor = value;

        var css = await GenerateAsync(settings);

        css.Should().NotContain("--cw-primary:");
        css.Should().NotContain(value);
        css.Should().Contain("--cw-success:#28a745;");
    }

    [Test]
    public async Task Disabling_accent_colours_still_writes_the_button_radius()
    {
        var settings = AllColours();
        settings.DisableAccentColors = true;
        settings.ButtonRadius = 12;

        (await GenerateAsync(settings)).Should().Be(":root{--cw-btn-radius:12px;}");
    }

    [Test]
    public async Task A_zero_radius_falls_back_to_the_theme()
    {
        var settings = AllColours();
        settings.ButtonRadius = 0;

        (await GenerateAsync(settings)).Should().NotContain("--cw-btn-radius");
    }

    [Test]
    public async Task Nothing_valid_gives_an_empty_string_not_an_empty_block()
    {
        var settings = new CwThemeSettings { PrimaryColor = "nope", ButtonRadius = 0 };

        (await GenerateAsync(settings)).Should().BeEmpty();
    }

    [Test]
    public async Task The_store_given_is_the_store_whose_settings_are_read()
    {
        var settingService = new Mock<ISettingService>();
        settingService.Setup(s => s.LoadSettingAsync<CwThemeSettings>(3)).ReturnsAsync(AllColours());

        await new CwThemeCssService(settingService.Object).GenerateRootCssAsync(3);

        settingService.Verify(s => s.LoadSettingAsync<CwThemeSettings>(3), Times.Once);
    }

    [Test]
    public async Task A_corner_radius_is_written_and_zero_falls_back_to_the_theme()
    {
        var settings = new CwThemeSettings { ButtonRadius = 0, CornerRadius = 16 };
        (await GenerateAsync(settings)).Should().Be(":root{--cw-radius:16px;}");

        settings.CornerRadius = 0;
        (await GenerateAsync(settings)).Should().BeEmpty();
    }

    [Test]
    public async Task A_corner_radius_above_the_maximum_is_capped()
    {
        var settings = new CwThemeSettings { ButtonRadius = 0, CornerRadius = 500 };

        (await GenerateAsync(settings)).Should().Be(":root{--cw-radius:48px;}");
    }

    [Test]
    public async Task A_static_font_writes_one_font_face_per_weight_then_the_font_variable()
    {
        var settings = new CwThemeSettings { ButtonRadius = 0, FontFamily = "poppins" };

        var css = await GenerateAsync(settings);

        foreach (var weight in new[] { "400", "500", "600", "700" })
            css.Should().Contain($"font-weight:{weight};font-display:swap;src:url(\"/Plugins/CW.ThemeCore/Content/Fonts/poppins/poppins-{weight}.woff2\") format(\"woff2\");}}");
        css.Should().EndWith(":root{--cw-font:\"Poppins\",\"Segoe UI\", Roboto, \"Helvetica Neue\", Arial, sans-serif;}");
        css.IndexOf("@font-face", StringComparison.Ordinal).Should().Be(0);
    }

    [Test]
    public async Task A_variable_font_writes_one_font_face_for_its_weight_range()
    {
        var settings = new CwThemeSettings { ButtonRadius = 0, FontFamily = "Inter" };

        var css = await GenerateAsync(settings);

        css.Should().Contain("font-family:\"Inter\";font-style:normal;font-weight:400 700;");
        css.Split("@font-face").Length.Should().Be(2);
    }

    [Test]
    public async Task The_fonts_url_given_by_the_page_is_used()
    {
        var settingService = new Mock<ISettingService>();
        settingService.Setup(s => s.LoadSettingAsync<CwThemeSettings>(1))
            .ReturnsAsync(new CwThemeSettings { ButtonRadius = 0, FontFamily = "lato" });

        var css = await new CwThemeCssService(settingService.Object).GenerateRootCssAsync(1, "/shop/Plugins/CW.ThemeCore/Content/Fonts/");

        css.Should().Contain("url(\"/shop/Plugins/CW.ThemeCore/Content/Fonts/lato/lato-700.woff2\")");
    }

    [TestCase("comic-sans")]
    [TestCase("poppins;}body{display:none")]
    [TestCase("")]
    [TestCase(null)]
    public async Task An_empty_or_unknown_font_writes_nothing(string key)
    {
        var settings = new CwThemeSettings { ButtonRadius = 0, FontFamily = key };

        (await GenerateAsync(settings)).Should().BeEmpty();
    }

    [Test]
    public async Task Disabling_accent_colours_still_writes_the_font_and_corner_radius()
    {
        var settings = AllColours();
        settings.DisableAccentColors = true;
        settings.ButtonRadius = 0;
        settings.CornerRadius = 10;
        settings.FontFamily = "roboto";

        var css = await GenerateAsync(settings);

        css.Should().Contain("@font-face{font-family:\"Roboto\"");
        css.Should().EndWith(":root{--cw-radius:10px;--cw-font:\"Roboto\",\"Segoe UI\", Roboto, \"Helvetica Neue\", Arial, sans-serif;}");
        css.Should().NotContain("--cw-primary");
    }

    #endregion
}
