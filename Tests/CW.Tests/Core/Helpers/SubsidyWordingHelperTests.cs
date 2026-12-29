using System.Text.RegularExpressions;
using AwesomeAssertions;
using Moq;
using Nop.Core;
using Nop.Core.Domain.Logging;
using Nop.Core.Domain.Messages;
using Nop.Data;
using Nop.Plugin.CW.Core;
using Nop.Plugin.CW.Core.Domain.Settings;
using Nop.Plugin.CW.Core.Helpers;
using Nop.Plugin.CW.Core.Services.Approvals;
using Nop.Plugin.CW.Dashboard.Infrastructure;
using Nop.Services.Localization;
using Nop.Services.Messages;
using Nop.Services.ScheduleTasks;
using NUnit.Framework;

namespace CW.Tests.Core.Helpers;

/// <summary>
/// The word subsidy in a text, changed into allowance for a store that reads it so
/// </summary>
[TestFixture]
public class SubsidyWordingHelperTests
{
    [TestCase("Subsidy", "Allowance")]
    [TestCase("Subsidies", "Allowances")]
    [TestCase("SUBSIDY", "ALLOWANCE")]
    [TestCase("Your subsidies:", "Your allowances:")]
    [TestCase("Subsidy (items)", "Allowance (items)")]
    [TestCase("Subsidy $", "Allowance $")]
    [TestCase("Total before subsidy and credit", "Total before allowance and credit")]
    [TestCase("no money credit on this subsidy.", "no money credit on this allowance.")]
    [TestCase("keep the subsidy's.", "keep the allowance's.")]
    [TestCase("A subsidy ends", "An allowance ends")]
    [TestCase("needs a subsidy", "needs an allowance")]
    [TestCase("a  subsidy", "an  allowance")]
    [TestCase("Edited an subsidy ('{0}')", "Edited an allowance ('{0}')")]
    [TestCase("a new subsidy", "a new allowance")]
    [TestCase("Subsidy & CreditNote", "Allowance & CreditNote")]
    [TestCase("<strong>subsidy</strong>", "<strong>allowance</strong>")]
    public void The_word_changes_with_its_number_its_case_and_its_article(string text, string expected)
    {
        SubsidyWordingHelper.Apply(text, SubsidyWording.Allowance).Should().Be(expected);
    }

    [TestCase("%Subsidy.DaysLeft% day(s)")]
    [TestCase("%if (%Subsidy.SubsidyName% != \"\") yes endif%")]
    [TestCase("<a href=\"https://shop.example/customer/subsidies\" title=\"subsidy\">open</a>")]
    [TestCase("https://shop.example/subsidy")]
    [TestCase("see /customer/subsidies")]
    [TestCase("subsidy@example.com")]
    [TestCase("SubsidyCatalog")]
    [TestCase("plugins.cw.core.subsidy.topup")]
    [TestCase("A subsidiary company")]
    public void Codes_links_and_names_the_word_is_only_a_part_of_stay(string text)
    {
        SubsidyWordingHelper.Apply(text, SubsidyWording.Allowance).Should().Be(text);
    }

    [Test]
    public void A_text_with_codes_changes_only_around_them()
    {
        SubsidyWordingHelper.Apply("Your subsidy at %Store.Name% ends in %Subsidy.DaysLeft% day(s)", SubsidyWording.Allowance)
            .Should().Be("Your allowance at %Store.Name% ends in %Subsidy.DaysLeft% day(s)");
    }

    [TestCase(SubsidyWording.Subsidy)]
    [TestCase((SubsidyWording)7)]
    public void Any_other_wording_leaves_the_text_as_it_is(SubsidyWording wording)
    {
        const string text = "A subsidy";

        SubsidyWordingHelper.Apply(text, wording).Should().BeSameAs(text);
    }

    [TestCase(null)]
    [TestCase("")]
    [TestCase("Save")]
    public void A_text_without_the_word_is_returned_as_it_is(string? text)
    {
        SubsidyWordingHelper.Apply(text, SubsidyWording.Allowance).Should().BeSameAs(text);
    }

    #region Every text the plugins install

    /// <summary>
    /// Every text CW.Core installs and shows, read by running its install steps: language resources, message templates
    /// and activity type names. And the Dashboard's language resources.
    /// </summary>
    private static async Task<List<string>> InstalledTextsAsync()
    {
        var texts = new List<string>(DashboardLocaleResources.All.Values);

        var localization = new Mock<ILocalizationService>();
        localization.Setup(service => service.AddOrUpdateLocaleResourceAsync(It.IsAny<IDictionary<string, string>>(), It.IsAny<int?>()))
            .Callback((IDictionary<string, string> resources, int? _) => texts.AddRange(resources.Values)).Returns(Task.CompletedTask);
        localization.Setup(service => service.AddOrUpdateLocaleResourceAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string>()))
            .Callback((string _, string value, string _) => texts.Add(value)).Returns(Task.CompletedTask);

        var templates = new Mock<IMessageTemplateService>();
        templates.Setup(service => service.GetMessageTemplatesByNameAsync(It.IsAny<string>(), It.IsAny<int?>())).ReturnsAsync(new List<MessageTemplate>());
        templates.Setup(service => service.InsertMessageTemplateAsync(It.IsAny<MessageTemplate>()))
            .Callback((MessageTemplate template) => texts.AddRange([template.Subject, template.Body])).Returns(Task.CompletedTask);

        var emailAccounts = new Mock<IEmailAccountService>();
        emailAccounts.Setup(service => service.GetAllEmailAccountsAsync()).ReturnsAsync(new List<EmailAccount> { new() { Id = 1 } });

        var plugin = TestObject.Create<CWCorePlugin>();
        TestObject.Set(plugin, "_localizationService", localization.Object);
        TestObject.Set(plugin, "_messageTemplateService", templates.Object);
        TestObject.Set(plugin, "_emailAccountService", emailAccounts.Object);
        TestObject.Set(plugin, "_emailAccountSettings", new EmailAccountSettings());

        var activityTypes = new Mock<IRepository<ActivityLogType>>();
        activityTypes.Setup(repository => repository.Table).Returns(new List<ActivityLogType>().AsQueryable());
        activityTypes.Setup(repository => repository.InsertAsync(It.IsAny<ActivityLogType>(), It.IsAny<bool>()))
            .Callback((ActivityLogType type, bool _) => texts.Add(type.Name)).Returns(Task.CompletedTask);
        TestObject.Set(plugin, "_activityLogTypeRepository", activityTypes.Object);

        await new OrderApprovalInstallService(new EmailAccountSettings(), emailAccounts.Object, localization.Object, templates.Object,
            new Mock<IScheduleTaskService>().Object).InstallOrUpdateAsync();

        await TestObject.InvokeAsync(plugin, "InstallActivityLogTypesAsync");
        await TestObject.InvokeAsync(plugin, "AddOrUpdateLocaleResources");
        await TestObject.InvokeAsync(plugin, "InstallReturnReceiptTemplateAsync");
        await TestObject.InvokeAsync(plugin, "InstallReturnApprovalTemplatesAsync");
        await TestObject.InvokeAsync(plugin, "InstallReturnOutcomeTemplatesAsync");
        await TestObject.InvokeAsync(plugin, "InstallCustomerRegistrationTemplateAsync");
        await TestObject.InvokeAsync(plugin, "InstallSubsidyExpiryReminderTemplatesAsync");

        return texts;
    }

    [Test]
    public async Task Every_installed_text_reads_well_with_the_other_word()
    {
        var texts = (await InstalledTextsAsync()).Where(SubsidyWordingHelper.Mentions).ToList();

        texts.Should().HaveCountGreaterThan(130, "the install steps give their texts to this test")
            .And.Contain(text => text.StartsWith("Edit a") && text.EndsWith("subsidy"), "the activity types are among them");

        var changed = texts.Select(text => SubsidyWordingHelper.Apply(text, SubsidyWording.Allowance)).ToList();

        //what is left after the codes and the tags are taken out is what a person reads
        changed.Select(text => Regex.Replace(text, @"%[\w.()]+%|<[^>]+>", " "))
            .Where(text => Regex.IsMatch(text, @"subsid|\ba allowance|\ban? an? ", RegexOptions.IgnoreCase))
            .Should().BeEmpty();
    }

    [Test]
    public async Task No_installed_text_says_allowance_by_itself()
    {
        (await InstalledTextsAsync()).Should().NotContain(text => text.Contains("allowance", StringComparison.OrdinalIgnoreCase),
            "a store that reads subsidy would see it");
    }

    #endregion
}
