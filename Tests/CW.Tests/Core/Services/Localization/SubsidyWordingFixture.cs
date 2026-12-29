using System.Reflection;
using Moq;
using Nop.Core;
using Nop.Core.Domain.Localization;
using Nop.Core.Domain.Stores;
using Nop.Plugin.CW.Core.Services.Localization;
using Nop.Services.Configuration;
using Nop.Services.Localization;

namespace CW.Tests.Core.Services.Localization;

/// <summary>
/// Two stores, one that reads subsidy and one that reads allowance, and the services that show a text for them
/// </summary>
internal class SubsidyWordingFixture
{
    public const int SubsidyStoreId = 1;
    public const int AllowanceStoreId = 2;

    /// <summary>
    /// The store of the address the site is open on
    /// </summary>
    public int CurrentStoreId { get; set; } = SubsidyStoreId;

    public ISubsidyWordingService Wording { get; }

    public SubsidyWordingFixture()
    {
        var settings = new Mock<ISettingService>();
        settings.Setup(service => service.GetSettingByKeyAsync("MultiStoreSettings.SubsidyWordingId", 0, It.IsAny<int>(), true))
            .ReturnsAsync((string _, int _, int storeId, bool _) => storeId == AllowanceStoreId ? 1 : 0);

        var storeContext = new Mock<IStoreContext>();
        storeContext.Setup(context => context.GetCurrentStoreAsync()).ReturnsAsync(() => new Store { Id = CurrentStoreId });

        Wording = new SubsidyWordingService(settings.Object, storeContext.Object);
    }

    /// <summary>
    /// The localization service over the given resources, by key in lower case
    /// </summary>
    public LocalizationOverrideService Localization(Dictionary<string, string>? resources = null)
    {
        var service = new Mock<LocalizationOverrideService>(null!, null!, null!, null!, null!, null!, null!, null!, Wording) { CallBase = true };

        service.Setup(mock => mock.GetAllResourceValuesAsync(It.IsAny<int>(), It.IsAny<bool?>()))
            .ReturnsAsync((resources ?? []).ToDictionary(resource => resource.Key, resource => new KeyValuePair<int, string>(1, resource.Value)));

        var workContext = new Mock<IWorkContext>();
        workContext.Setup(context => context.GetWorkingLanguageAsync()).ReturnsAsync(new Language { Id = 1 });

        var languages = new Mock<ILanguageService>();
        languages.Setup(mock => mock.GetAllLanguagesAsync(It.IsAny<bool>(), It.IsAny<int>())).ReturnsAsync(new List<Language> { new() { Id = 1 } });

        TestObject.Set(service.Object, "_localizationSettings", new LocalizationSettings { LoadAllLocaleRecordsOnStartup = true });
        TestObject.Set(service.Object, "_workContext", workContext.Object);
        TestObject.Set(service.Object, "_languageService", languages.Object);
        FillWithMocks(service.Object);

        return service.Object;
    }

    /// <summary>
    /// Gives every service a class asks for that is not set yet a mock that answers with defaults
    /// </summary>
    public static void FillWithMocks(object target)
    {
        for (var type = target.GetType(); type != null; type = type.BaseType)
        {
            foreach (var field in type.GetFields(BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.DeclaredOnly)
                .Where(field => field.FieldType.IsInterface && field.GetValue(target) == null))
                field.SetValue(target, ((Mock)Activator.CreateInstance(typeof(Mock<>).MakeGenericType(field.FieldType))!).Object);
        }
    }
}
