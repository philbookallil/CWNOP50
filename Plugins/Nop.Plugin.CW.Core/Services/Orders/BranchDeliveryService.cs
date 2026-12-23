using Nop.Core.Domain.Common;
using Nop.Core.Domain.Customers;
using Nop.Plugin.CW.Core.Domain.Branches;
using Nop.Plugin.CW.Core.Infrastructure;
using Nop.Plugin.CW.Core.Services.Branches;
using Nop.Services.Common;
using Nop.Services.Customers;

namespace Nop.Plugin.CW.Core.Services.Orders;

/// <summary>
/// The delivery address of orders without a packname in the stores that deliver them only to the customer's branch
/// </summary>
/// <remarks>
/// nop ships an order to one of the customer's own addresses, and reads shipping rates and tax from it, so the branch's
/// address reaches the order as a copy in the customer's address book. The copy is compared with the branch's address
/// each time: when the branch's address changes, or the customer edits the copy, a new one is made.
/// </remarks>
public class BranchDeliveryService : IBranchDeliveryService
{
    #region Fields

    protected readonly AddressSettings _addressSettings;
    protected readonly IAddressService _addressService;
    protected readonly IBranchService _branchService;
    protected readonly ICustomerService _customerService;
    protected readonly IEnumerable<IBranchDeliveryProvider> _providers;

    #endregion

    #region Ctor

    public BranchDeliveryService(AddressSettings addressSettings,
        IAddressService addressService,
        IBranchService branchService,
        ICustomerService customerService,
        IEnumerable<IBranchDeliveryProvider> providers)
    {
        _addressSettings = addressSettings;
        _addressService = addressService;
        _branchService = branchService;
        _customerService = customerService;
        _providers = providers;
    }

    #endregion

    #region Utilities

    /// <summary>
    /// The provider that limits the store, or null
    /// </summary>
    /// <param name="storeId">Store identifier</param>
    /// <returns>
    /// A task that represents the asynchronous operation
    /// The task result contains the provider
    /// </returns>
    protected virtual async Task<IBranchDeliveryProvider> GetProviderAsync(int storeId)
    {
        foreach (var provider in _providers)
        {
            if (await provider.AppliesToStoreAsync(storeId))
                return provider;
        }

        return null;
    }

    /// <summary>
    /// The customer's branch and its address, both null when the store is not limited, the customer has no branch of the
    /// store, or orders cannot go to that branch
    /// </summary>
    /// <param name="customer">Customer</param>
    /// <param name="storeId">Store identifier</param>
    /// <returns>
    /// A task that represents the asynchronous operation
    /// The task result contains the branch and its address
    /// </returns>
    protected virtual async Task<(Branch branch, Address address)> GetBranchAddressAsync(Customer customer, int storeId)
    {
        if (await GetProviderAsync(storeId) is not { } provider)
            return (null, null);

        //a customer can order in another store than their branch's
        if (await _branchService.GetBranchByCustomerIdAsync(customer.Id) is not { } branch || branch.StoreId != storeId)
            return (null, null);

        return await provider.GetBranchAddressAsync(branch) is { } address ? (branch, address) : (null, null);
    }

    /// <summary>
    /// The branch's address with the customer's name and e-mail, not saved
    /// </summary>
    /// <param name="branchAddress">The branch's address</param>
    /// <param name="branch">The branch</param>
    /// <param name="customer">The customer</param>
    /// <returns>The copy</returns>
    protected virtual Address CopyForCustomer(Address branchAddress, Branch branch, Customer customer)
    {
        var copy = _addressService.CloneAddress(branchAddress);
        copy.FirstName = customer.FirstName;
        copy.LastName = customer.LastName;

        //a customer without an e-mail keeps the branch's: placement refuses an address without a valid one
        if (!string.IsNullOrWhiteSpace(customer.Email))
            copy.Email = customer.Email;

        copy.Company = _addressSettings.CompanyEnabled ? branch.Name : null;
        copy.CreatedOnUtc = DateTime.UtcNow;

        return copy;
    }

    #endregion

    #region Methods

    public virtual async Task<bool> IsLimitedAsync(int storeId) => await GetProviderAsync(storeId) != null;

    public virtual async Task<bool> HasBranchAddressAsync(Customer customer, int storeId)
    {
        ArgumentNullException.ThrowIfNull(customer);

        return (await GetBranchAddressAsync(customer, storeId)).address != null;
    }

    public virtual async Task<BranchDelivery> SetDeliveryAddressAsync(Customer customer, int storeId)
    {
        ArgumentNullException.ThrowIfNull(customer);

        var (branch, branchAddress) = await GetBranchAddressAsync(customer, storeId);

        if (branchAddress == null)
            return null;

        var copy = CopyForCustomer(branchAddress, branch, customer);
        var ownAddresses = await _customerService.GetAddressesByCustomerIdAsync(customer.Id);

        var address = _addressService.FindAddress(ownAddresses.ToList(), copy.FirstName, copy.LastName, copy.PhoneNumber,
            copy.Email, copy.FaxNumber, copy.Company, copy.Address1, copy.Address2, copy.City, copy.County,
            copy.StateProvinceId, copy.ZipPostalCode, copy.CountryId, copy.CustomAttributes);

        if (address == null)
        {
            address = copy;
            await _addressService.InsertAddressAsync(address);
            await _customerService.InsertCustomerAddressAsync(customer, address);
        }

        if (customer.ShippingAddressId != address.Id)
        {
            customer.ShippingAddressId = address.Id;
            await _customerService.UpdateCustomerAsync(customer);
        }

        return new BranchDelivery(address, branch.Name);
    }

    #endregion
}
