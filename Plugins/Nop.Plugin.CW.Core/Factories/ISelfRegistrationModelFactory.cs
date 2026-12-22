using Nop.Plugin.CW.Core.Models.Registration;
using Nop.Plugin.CW.Core.Services.Registration;

namespace Nop.Plugin.CW.Core.Factories;

/// <summary>
/// Prepares CW's fields of the storefront registration form
/// </summary>
public interface ISelfRegistrationModelFactory
{
    /// <summary>
    /// Prepares CW's fields of the store's registration form
    /// </summary>
    /// <param name="storeId">Store identifier</param>
    /// <param name="posted">What the form posted, to show again after a refusal; null on a first visit</param>
    /// <returns>
    /// A task that represents the asynchronous operation
    /// The task result contains the model, or null when the store has no active branch
    /// </returns>
    Task<SelfRegistrationFormModel> PrepareSelfRegistrationFormModelAsync(int storeId, SelfRegistrationChoice posted);
}
