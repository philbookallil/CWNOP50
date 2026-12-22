namespace Nop.Plugin.CW.Core.Services.Registration;

/// <summary>
/// The text of the storefront self-registration, installed with the plugin's other resources
/// </summary>
public static class SelfRegistrationLocaleResources
{
    /// <summary>
    /// Every resource of the self-registration, by key
    /// </summary>
    public static Dictionary<string, string> Resources => new()
    {
        //store settings, Registration card
        ["Plugins.CW.Core.Admin.MultiStores.Settings.RegistrationDepartmentMode"] = "Department on the registration form",
        ["Plugins.CW.Core.Admin.MultiStores.Settings.RegistrationDepartmentMode.Hint"] = "Whether people registering on the storefront pick their department. Offered only while the store creates a packname for each branch customer (Use staff as packnames), because the department is the packname's, only when the store has an active department, and only when the store's registration method (Customer settings) is Admin approval: the department decides the catalogue and the order approval rule, so an administrator checks it before the account can be used.",
        ["Plugins.CW.Core.Admin.MultiStores.Settings.RegistrationSubsidyMode"] = "Subsidy on the registration form",
        ["Plugins.CW.Core.Admin.MultiStores.Settings.RegistrationSubsidyMode.Hint"] = "Whether people registering on the storefront pick one of the subsidies listed below. Offered only while subsidies are on and the store creates a packname for each branch customer, because the subsidy is assigned to the packname, and only when the store's registration method (Customer settings) is Admin approval, so an administrator checks the subsidy before the credit can be spent.",
        ["Plugins.CW.Core.Admin.MultiStores.Settings.RegistrationSubsidyIds"] = "Subsidies offered at registration",
        ["Plugins.CW.Core.Admin.MultiStores.Settings.RegistrationSubsidyIds.Hint"] = "The active subsidies a person may pick when registering. A subsidy that is switched off or deleted drops off the form.",
        ["Plugins.CW.Core.Admin.MultiStores.Settings.RegistrationFieldMode.Hidden"] = "Not shown",
        ["Plugins.CW.Core.Admin.MultiStores.Settings.RegistrationFieldMode.Optional"] = "Optional",
        ["Plugins.CW.Core.Admin.MultiStores.Settings.RegistrationFieldMode.Required"] = "Required",

        //the storefront form
        ["Plugins.CW.Core.Registration.Title"] = "Your organisation",
        ["Plugins.CW.Core.Registration.Branch"] = "Branch",
        ["Plugins.CW.Core.Registration.Branch.Select"] = "Select your branch",
        ["Plugins.CW.Core.Registration.Branch.Required"] = "Select your branch.",
        ["Plugins.CW.Core.Registration.Department"] = "Department",
        ["Plugins.CW.Core.Registration.Department.Select"] = "Select your department",
        ["Plugins.CW.Core.Registration.Department.None"] = "No department",
        ["Plugins.CW.Core.Registration.Department.Required"] = "Select your department.",
        ["Plugins.CW.Core.Registration.Subsidy"] = "Subsidy",
        ["Plugins.CW.Core.Registration.Subsidy.None"] = "No subsidy",
        ["Plugins.CW.Core.Registration.Subsidy.Required"] = "Select a subsidy.",
        ["Plugins.CW.Core.Registration.PackNameExists"] = "This branch already has someone set up under your name. Contact the store to be given access.",

        //log
        ["Plugins.CW.Core.Registration.PackNameNotCreated"] = "Registration of {0}: the customer was linked to the branch but got no packname. {1}"
    };
}
