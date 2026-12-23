using Nop.Core.Domain.Common;
using Nop.Plugin.CW.Core.Domain.Branches;
using Nop.Plugin.CW.Core.Infrastructure;
using Nop.Services.Common;

namespace Nop.Plugin.Integration.Odoo.Services;

/// <summary>
/// Limits the orders without a packname of every store linked to Odoo to the customer's branch: Odoo takes such an order
/// only at the address of the branch's own contact, the one the branch sync keeps in step.
/// </summary>
public class OdooBranchDeliveryProvider : IBranchDeliveryProvider
{
    private readonly IAddressService _addressService;
    private readonly IGenericAttributeService _genericAttributeService;
    private readonly IOdooStoreMapService _storeMapService;

    public OdooBranchDeliveryProvider(IAddressService addressService,
        IGenericAttributeService genericAttributeService,
        IOdooStoreMapService storeMapService)
    {
        _addressService = addressService;
        _genericAttributeService = genericAttributeService;
        _storeMapService = storeMapService;
    }

    /// <inheritdoc/>
    public async Task<bool> AppliesToStoreAsync(int storeId) =>
        await _storeMapService.IsNopStoreMappedAsync(storeId);

    /// <inheritdoc/>
    public async Task<Address> GetBranchAddressAsync(Branch branch)
    {
        ArgumentNullException.ThrowIfNull(branch);

        //a branch that is not linked to an Odoo contact cannot be named on an order
        if (!int.TryParse(branch.CardCode, out var contactId) || contactId <= 0)
            return null;

        var addressId = await _genericAttributeService.GetAttributeAsync<int>(branch, OdooConstants.BranchAddressIdAttribute);

        return addressId > 0 ? await _addressService.GetAddressByIdAsync(addressId) : null;
    }
}
