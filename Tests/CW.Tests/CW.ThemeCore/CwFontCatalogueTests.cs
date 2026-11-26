using AwesomeAssertions;
using Nop.Plugin.CW.ThemeCore.Domain.Fonts;
using NUnit.Framework;

namespace CW.Tests.CW.ThemeCore;

/// <summary>
/// The fonts a store can choose. Every file the catalogue names must be shipped with the plugin, with its licence, or
/// the storefront would ask for a font that is not there and quietly fall back.
/// </summary>
[TestFixture]
public class CwFontCatalogueTests
{
    #region Utilities

    /// <summary>The plugin's source Fonts folder, found from the test run's folder upwards</summary>
    private static string FontsFolder()
    {
        var directory = new DirectoryInfo(TestContext.CurrentContext.TestDirectory);
        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "NopCommerce.sln")))
            directory = directory.Parent;

        directory.Should().NotBeNull("the tests run inside the repository");
        return Path.Combine(directory!.FullName, "Plugins", "Nop.Plugin.CW.ThemeCore", "Content", "Fonts");
    }

    #endregion

    #region Tests

    [Test]
    public void Every_file_the_catalogue_names_is_shipped_with_its_licence()
    {
        var folder = FontsFolder();

        foreach (var font in CwFontCatalogue.Fonts)
        {
            File.Exists(Path.Combine(folder, font.Key, "OFL.txt")).Should().BeTrue($"{font.Name} ships its licence");
            foreach (var face in font.Faces)
                File.Exists(Path.Combine(folder, font.Key, face.FileName)).Should().BeTrue($"{font.Name} ships {face.FileName}");
        }
    }

    [Test]
    public void Keys_are_unique_and_safe_in_a_url_and_in_css()
    {
        CwFontCatalogue.Fonts.Select(font => font.Key).Should().OnlyHaveUniqueItems();

        foreach (var font in CwFontCatalogue.Fonts)
        {
            font.Key.Should().MatchRegex("^[a-z0-9-]+$");
            font.Family.Should().MatchRegex("^[A-Za-z0-9 ]+$");
            font.Faces.Should().NotBeEmpty();
            foreach (var face in font.Faces)
            {
                face.Weight.Should().MatchRegex("^[1-9]00( [1-9]00)?$");
                face.FileName.Should().MatchRegex(@"^[a-z0-9-]+\.woff2$");
            }
        }
    }

    [TestCase("poppins", "Poppins")]
    [TestCase("POPPINS", "Poppins")]
    [TestCase(" open-sans ", "Open Sans")]
    public void A_key_is_found_whatever_its_case_and_spacing(string key, string name)
    {
        CwFontCatalogue.Find(key)!.Name.Should().Be(name);
    }

    [TestCase("")]
    [TestCase("  ")]
    [TestCase(null)]
    [TestCase("arial")]
    public void An_empty_or_unknown_key_finds_nothing(string key)
    {
        CwFontCatalogue.Find(key).Should().BeNull();
    }

    #endregion
}
