using AwesomeAssertions;
using Nop.Core.Domain.Messages;
using Nop.Plugin.CW.Core.Extensions;
using Nop.Plugin.CW.Core.Services.Localization;
using NUnit.Framework;

namespace CW.Tests.Core.Services.Localization;

/// <summary>
/// Texts read through nop's localization service, in the word of the store they are read for
/// </summary>
[TestFixture]
public class LocalizationOverrideServiceTests
{
    private SubsidyWordingFixture _fixture = null!;
    private LocalizationOverrideService _localization = null!;

    [SetUp]
    public void SetUp()
    {
        _fixture = new SubsidyWordingFixture();
        _localization = _fixture.Localization(new()
        {
            ["cw.title"] = "My Subsidies",
            ["cw.save"] = "Save",
            ["plugins.cw.core.order.paymentmethod.subsidy"] = "Subsidy",
            ["plugins.cw.core.order.paymentmethod.subsidyandcreditnote"] = "Subsidy & CreditNote"
        });
    }

    [TestCase(SubsidyWordingFixture.SubsidyStoreId, "My Subsidies")]
    [TestCase(SubsidyWordingFixture.AllowanceStoreId, "My Allowances")]
    public async Task A_resource_is_read_in_the_word_of_the_store_the_site_is_open_on(int storeId, string expected)
    {
        _fixture.CurrentStoreId = storeId;

        (await _localization.GetResourceAsync("CW.Title")).Should().Be(expected, "a page, a label and a menu ask this way");
        (await _localization.GetResourceAsync("CW.Title", 1)).Should().Be(expected);
        (await _localization.GetResourceAsync("CW.Save")).Should().Be("Save");
    }

    [Test]
    public async Task Inside_the_window_the_word_is_the_one_of_its_store_and_the_page_s_comes_back_after()
    {
        using (SubsidyWordingScope.Begin(SubsidyWordingFixture.AllowanceStoreId))
        {
            (await _localization.GetResourceAsync("CW.Title")).Should().Be("My Allowances");

            using (SubsidyWordingScope.Begin(SubsidyWordingFixture.SubsidyStoreId))
                (await _localization.GetResourceAsync("CW.Title")).Should().Be("My Subsidies");

            (await _localization.GetResourceAsync("CW.Title")).Should().Be("My Allowances", "the outer window is open again");
        }

        SubsidyWordingScope.CurrentStoreId.Should().BeNull();
        (await _localization.GetResourceAsync("CW.Title")).Should().Be("My Subsidies");
    }

    [Test]
    public async Task A_message_template_changes_only_while_an_e_mail_is_prepared()
    {
        _fixture.CurrentStoreId = SubsidyWordingFixture.AllowanceStoreId;
        var template = new MessageTemplate { Subject = "Your subsidy", Body = "A subsidy ends", BccEmailAddresses = "subsidy team <team@example.com>" };

        (await _localization.GetLocalizedAsync(template, entity => entity.Subject, 1)).Should().Be("Your subsidy", "the edit page shows what is stored");

        using var window = SubsidyWordingScope.Begin(SubsidyWordingFixture.AllowanceStoreId);

        (await _localization.GetLocalizedAsync(template, entity => entity.Subject, 1)).Should().Be("Your allowance");
        (await _localization.GetLocalizedAsync(template, entity => entity.Body, 1)).Should().Be("An allowance ends");
        (await _localization.GetLocalizedAsync(template, entity => entity.BccEmailAddresses, 1)).Should().Be("subsidy team <team@example.com>");
        (await _localization.GetLocalizedAsync(template, entity => entity.EmailAccountId, 1)).Should().Be(0);
        template.Subject.Should().Be("Your subsidy", "the template itself is never changed");
    }

    [Test]
    public async Task The_name_of_anything_else_stays_as_staff_typed_it()
    {
        using var window = SubsidyWordingScope.Begin(SubsidyWordingFixture.AllowanceStoreId);

        (await _localization.GetLocalizedAsync(new Nop.Core.Domain.Catalog.Product { Name = "Subsidy shirt" }, product => product.Name, 1))
            .Should().Be("Subsidy shirt");
    }

    [TestCase("Subsidy", "Allowance")]
    [TestCase("Subsidy & CreditNote", "Allowance & CreditNote")]
    [TestCase("CreditNote", "CreditNote")]
    [TestCase("Check / Money Order", "Check / Money Order")]
    [TestCase(null, null)]
    public async Task The_payment_method_of_an_order_subsidy_paid_for_takes_the_store_s_word(string? paymentMethod, string? expected)
    {
        (await _localization.GetOrderPaymentMethodTextAsync(paymentMethod)).Should().Be(paymentMethod, "nothing changes for a store that reads subsidy");

        _fixture.CurrentStoreId = SubsidyWordingFixture.AllowanceStoreId;

        (await _localization.GetOrderPaymentMethodTextAsync(paymentMethod)).Should().Be(expected);
        (await _localization.GetOrderPaymentMethodTextAsync(paymentMethod, 1)).Should().Be(expected);
    }
}
