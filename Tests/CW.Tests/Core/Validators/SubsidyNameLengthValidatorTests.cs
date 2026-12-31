using AwesomeAssertions;
using FluentValidation;
using Moq;
using Nop.Plugin.CW.Core.Areas.Admin.Models.Subsidies;
using Nop.Plugin.CW.Core.Areas.Admin.Validators.Subsidies;
using Nop.Services.Localization;
using NUnit.Framework;

namespace CW.Tests.Core.Validators;

/// <summary>
/// A subsidy or a product group with a text longer than its column is refused on the form, before the database refuses it
/// </summary>
[TestFixture]
public class SubsidyNameLengthValidatorTests
{
    private ILocalizationService _localizationService = null!;

    [SetUp]
    public void SetUp()
    {
        var localizationService = new Mock<ILocalizationService>();
        localizationService.Setup(mock => mock.GetResourceAsync(It.IsAny<string>())).ReturnsAsync((string key) => key);
        _localizationService = localizationService.Object;
    }

    private static async Task<string[]> InvalidFieldsAsync<T>(IValidator<T> validator, T model) =>
        (await validator.ValidateAsync(model)).Errors.Select(error => error.PropertyName).Distinct().ToArray();

    [TestCase(100, 255, new string[0])]
    [TestCase(101, 255, new[] { "Name" })]
    [TestCase(100, 256, new[] { "Description" })]
    public async Task Subsidy(int name, int description, string[] invalid)
    {
        var model = new SubsidyModel
        {
            Name = new string('n', name), Description = new string('d', description),
            DurationStart = new DateTime(2027, 1, 1), DurationEnd = new DateTime(2027, 12, 31)
        };

        (await InvalidFieldsAsync(new SubsidyValidator(_localizationService), model)).Should().BeEquivalentTo(invalid);
    }

    [TestCase(100, 255, "#a1b2c3", new string[0])]
    [TestCase(100, 255, null, new string[0])]
    [TestCase(101, 255, "#a1b2c3", new[] { "Name" })]
    [TestCase(100, 256, "#a1b2c3", new[] { "Description" })]
    [TestCase(100, 255, "#a1b2c3d", new[] { "Colour" })]
    public async Task Product_group(int name, int description, string? colour, string[] invalid)
    {
        var model = new ProductGroupModel { Name = new string('n', name), Description = new string('d', description), Colour = colour };

        (await InvalidFieldsAsync(new ProductGroupValidator(_localizationService), model)).Should().BeEquivalentTo(invalid);
    }
}
