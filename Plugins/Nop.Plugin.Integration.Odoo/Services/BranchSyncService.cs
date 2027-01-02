using Nop.Core.Domain.Common;
using Nop.Core.Domain.Directory;
using Nop.Plugin.CW.Core.Domain.Branches;
using Nop.Plugin.CW.Core.Services.Branches;
using Nop.Plugin.CW.Core.Services.PackNames;
using Nop.Plugin.Integration.Odoo.Models.Responses;
using Nop.Services.Common;
using Nop.Services.Directory;

namespace Nop.Plugin.Integration.Odoo.Services;

/// <summary>
/// Synchronises Odoo delivery addresses (res.partner, type=delivery) into CW.Core Branches,
/// driven by the <c>estore.store</c> model.
///
/// For each active Odoo store (estore.store):
///   - resolve the mapped nopCommerce store (via <see cref="IOdooStoreMapService"/>; run store sync first),
///   - upsert every company in partner_link_ids (res.partner, type company) as an invoiceable Head
///     Office: a top-level CW.Core <see cref="Branch"/> with the company's address,
///   - upsert each of that company's delivery addresses (res.partner, type delivery) as a Branch whose
///     parent is the Head Office; a contact the eStore marked as one of its own delivery addresses
///     (<c>estore_address_type</c>) is not a branch, and a branch made from it earlier is deactivated.
/// Every branch is keyed on CardCode = its Odoo res.partner id, and written through
/// <see cref="IBranchService"/> / <see cref="IAddressService"/>. A new branch then gets what CW.Core gives a
/// branch created in the admin (<see cref="IPackNameProvisioningService.ProvisionNewBranchAsync"/>: its default
/// packname list, when the store uses branches as packname lists and has the PackName feature on).
/// </summary>
public class BranchSyncService : IBranchSyncService
{
    #region Fields

    private readonly IOdooApiService _odooApiService;
    private readonly IOdooLogService _odooLogService;
    private readonly IOdooStoreMapService _storeMapService;
    private readonly IAddressService _addressService;
    private readonly ICountryService _countryService;
    private readonly IStateProvinceService _stateProvinceService;
    private readonly IBranchService _branchService;
    private readonly IPackNameProvisioningService _packNameProvisioningService;
    private readonly IGenericAttributeService _genericAttributeService;

    #endregion

    #region Ctor

    public BranchSyncService(
        IOdooApiService odooApiService,
        IOdooLogService odooLogService,
        IOdooStoreMapService storeMapService,
        IAddressService addressService,
        ICountryService countryService,
        IStateProvinceService stateProvinceService,
        IBranchService branchService,
        IPackNameProvisioningService packNameProvisioningService,
        IGenericAttributeService genericAttributeService)
    {
        _odooApiService = odooApiService;
        _odooLogService = odooLogService;
        _storeMapService = storeMapService;
        _addressService = addressService;
        _countryService = countryService;
        _stateProvinceService = stateProvinceService;
        _branchService = branchService;
        _packNameProvisioningService = packNameProvisioningService;
        _genericAttributeService = genericAttributeService;
    }

    #endregion

    #region Utilities

    /// <summary>
    /// Whether an Odoo delivery contact is a branch: it is, unless the eStore marked it as one of its own delivery
    /// addresses (<see cref="OdooPartnerResponse.AddressType"/> set, whatever the value).
    /// </summary>
    internal static bool IsBranchContact(OdooPartnerResponse partner) => string.IsNullOrWhiteSpace(partner.AddressType);

    /// <summary>
    /// The branch address the sync keeps in step with the branch's Odoo contact: the one it recorded, while that is still
    /// one of the branch's addresses. With nothing recorded yet, the oldest of them; with the recorded one removed, none,
    /// so a new address is made and an address added in nop is never taken over. Null also when the branch has none.
    /// </summary>
    /// <param name="branchAddresses">The branch's addresses, oldest first</param>
    /// <param name="recordedAddressId">The address id recorded on the branch; 0 when none</param>
    internal static Address SelectMaintainedAddress(IList<Address> branchAddresses, int recordedAddressId) =>
        recordedAddressId > 0
            ? branchAddresses.FirstOrDefault(address => address.Id == recordedAddressId)
            : branchAddresses.FirstOrDefault();

    /// <summary>
    /// Gives an Odoo contact without a name the one its branch takes: the name the branch already has, else the owner's
    /// name followed by the contact's city, street or Odoo id, the first there is. A branch needs a name, and Odoo lets a
    /// delivery address be saved without one. While the contact is active, the log asks for its name on every run.
    /// </summary>
    /// <param name="branch">The contact's branch; null when it has none yet</param>
    /// <param name="ownerName">The company of a delivery address; the Odoo store of a company</param>
    private async Task NameUnnamedContactAsync(int eventId, OdooPartnerResponse partner, Branch branch, string ownerName)
    {
        if (!string.IsNullOrWhiteSpace(partner.Name))
            return;

        if (!string.IsNullOrWhiteSpace(branch?.Name))
        {
            partner.Name = branch.Name;
        }
        else
        {
            var place = !string.IsNullOrWhiteSpace(partner.City) ? partner.City.Trim()
                : !string.IsNullOrWhiteSpace(partner.Street) ? partner.Street.Trim()
                : $"Odoo {partner.Id}";
            partner.Name = $"{ownerName} - {place}";
        }

        if (partner.Active)
            await LogWarningAsync(
                $"Odoo contact {partner.Id} has no name, so its branch is called '{partner.Name}'. Give the contact a name in Odoo and sync again.",
                eventId, "Branch", partner.Id, branch?.Id);
    }

    /// <summary>
    /// Reports the contacts Odoo returned in a shape that could not be read, each counted as skipped.
    /// </summary>
    /// <param name="role">What the contacts are, for the log</param>
    private async Task LogUnreadableContactsAsync(int eventId, OdooRecordPage<OdooPartnerResponse> page, string role, SyncTally tally)
    {
        foreach (var error in page.Errors)
        {
            var contact = error.OdooId is { } id ? $"Odoo contact {id}" : "An Odoo contact (id unreadable)";
            await LogErrorAsync($"{contact}, {role}, could not be read, so nothing of it was synced: {error.Message}",
                eventId, "Branch", error.OdooId, null);

            tally.Add(SyncOutcome.Skipped);
        }
    }

    /// <param name="parentBranchId">Null for a head office (company); the head office's branch id for a
    /// delivery address.</param>
    private async Task<Branch> CreateBranchAsync(int eventId, OdooPartnerResponse partner, string cardCode, int storeId,
        int? parentBranchId, IList<Country> allCountries, IDictionary<int, IList<StateProvince>> statesByCountryId)
    {
        var branch = new Branch
        {
            BranchCode = $"ODOO_{partner.Id}",
            Name = partner.Name,
            StoreId = storeId,
            ParentBranchId = parentBranchId,
            CardCode = cardCode,
            Active = partner.Active,
            CreatedOnUtc = DateTime.UtcNow,
            UpdatedOnUtc = DateTime.UtcNow,
            Deleted = false
        };

        await _branchService.InsertBranchAsync(branch);

        await LogInfoAsync(
            $"Created branch '{branch.Name}' (BranchCode: {branch.BranchCode}) from Odoo partner {partner.Id}.",
            eventId, "Branch", partner.Id, branch.Id);

        await SyncAddressAsync(eventId, branch, partner, allCountries, statesByCountryId);

        // The store's automation for a new branch, as when an admin creates one; it checks the setting and the
        // PackName feature itself.
        await _packNameProvisioningService.ProvisionNewBranchAsync(branch);

        return branch;
    }

    /// <summary>
    /// Brings a branch into line with its Odoo contact: name, active and parent. A field already equal is not assigned.
    /// </summary>
    /// <param name="parentBranchId">Null for a head office (company); the head office's branch id for a delivery
    /// address. Odoo is the source of the hierarchy, so it is re-applied on every update.</param>
    /// <returns>What changed, in field order; empty when nothing did</returns>
    internal static IList<string> ApplyPartnerToBranch(Branch branch, OdooPartnerResponse partner, int? parentBranchId)
    {
        var changed = new List<string>();

        if (!SameText(branch.Name, partner.Name))
        {
            branch.Name = partner.Name;
            changed.Add("name");
        }

        if (branch.Active != partner.Active)
        {
            branch.Active = partner.Active;
            changed.Add("active");
        }

        if (branch.ParentBranchId != parentBranchId)
        {
            branch.ParentBranchId = parentBranchId;
            changed.Add("parent");
        }

        return changed;
    }

    /// <summary>
    /// Brings an address into line with an Odoo contact: company, street, street 2, city, postcode, country, state, phone
    /// and email. A field already equal is not assigned, so a NULL column that Odoo sends empty stays NULL. The names are
    /// never written: Odoo's contact has one name, kept in the company.
    /// </summary>
    /// <param name="countryId">The nop country matched to the contact's, or null</param>
    /// <param name="stateProvinceId">The nop state matched to the contact's, or null</param>
    /// <returns>What changed, in field order; empty when nothing did</returns>
    internal static IList<string> ApplyPartnerToAddress(Address address, OdooPartnerResponse partner, int? countryId,
        int? stateProvinceId)
    {
        var changed = new List<string>();

        void Text(string current, string value, Action<string> assign, string field)
        {
            if (SameText(current, value))
                return;

            assign(value);
            changed.Add(field);
        }

        Text(address.Company, partner.Name, value => address.Company = value, "company");
        Text(address.Address1, partner.Street, value => address.Address1 = value, "street");
        Text(address.Address2, partner.Street2, value => address.Address2 = value, "street 2");
        Text(address.City, partner.City, value => address.City = value, "city");
        Text(address.ZipPostalCode, partner.Zip, value => address.ZipPostalCode = value, "postcode");

        if (address.CountryId != countryId)
        {
            address.CountryId = countryId;
            changed.Add("country");
        }

        if (address.StateProvinceId != stateProvinceId)
        {
            address.StateProvinceId = stateProvinceId;
            changed.Add("state");
        }

        Text(address.PhoneNumber, partner.Phone, value => address.PhoneNumber = value, "phone");
        Text(address.Email, partner.Email, value => address.Email = value, "email");

        return changed;
    }

    /// <summary>
    /// Whether two texts are equal, ordinally, null and empty being the same.
    /// </summary>
    private static bool SameText(string current, string value) =>
        string.Equals(current ?? string.Empty, value ?? string.Empty, StringComparison.Ordinal);

    /// <summary>
    /// Brings an existing branch and the address the sync keeps into line with the Odoo contact, saving only what
    /// changed.
    /// </summary>
    /// <param name="parentBranchId">Null for a head office (company); the head office's branch id for a
    /// delivery address. Odoo is the source of the hierarchy, so it is re-applied on every update.</param>
    /// <returns>Whether the branch or its address changed</returns>
    private async Task<bool> UpdateBranchAsync(int eventId, Branch branch, OdooPartnerResponse partner, int? parentBranchId,
        IList<Country> allCountries, IDictionary<int, IList<StateProvince>> statesByCountryId)
    {
        var branchChanges = ApplyPartnerToBranch(branch, partner, parentBranchId);
        if (branchChanges.Count > 0)
        {
            await _branchService.UpdateBranchAsync(branch);

            await LogInfoAsync(
                $"Updated branch '{branch.Name}' (ID {branch.Id}) from Odoo partner {partner.Id}: {string.Join(", ", branchChanges)}.",
                eventId, "Branch", partner.Id, branch.Id);
        }

        var addressChanged = await SyncAddressAsync(eventId, branch, partner, allCountries, statesByCountryId);

        if (branchChanges.Count == 0 && !addressChanged)
        {
            await LogInfoAsync($"Branch '{branch.Name}' (ID {branch.Id}) is unchanged (Odoo partner {partner.Id}).",
                eventId, "Branch", partner.Id, branch.Id);
        }

        return branchChanges.Count > 0 || addressChanged;
    }

    /// <summary>
    /// Creates or updates the nopCommerce <see cref="Address"/> the sync keeps in step with the branch's Odoo contact, and
    /// records which one it is on the branch (<see cref="OdooConstants.BranchAddressIdAttribute"/>, written only when it
    /// changes). That is the address recorded before, while it is still one of the branch's addresses; with nothing
    /// recorded yet, the oldest address linked to the branch (updated in place); otherwise a new address inserted and
    /// linked. An existing address is saved only when a field changed.
    /// </summary>
    /// <returns>Whether an address was created or changed; the record of which address it is does not count</returns>
    private async Task<bool> SyncAddressAsync(int eventId, Branch branch, OdooPartnerResponse partner,
        IList<Country> allCountries, IDictionary<int, IList<StateProvince>> statesByCountryId)
    {
        // Resolve country and state from Odoo Many2One fields.
        int? countryId = null;
        int? stateProvinceId = null;

        if (partner.CountryId is not null)
        {
            var matchedCountry = allCountries.FirstOrDefault(c =>
                string.Equals(c.Name, partner.CountryId.Name, StringComparison.OrdinalIgnoreCase));
            countryId = matchedCountry?.Id;

            if (countryId.HasValue && partner.StateId is not null)
            {
                // Odoo state names look like "New South Wales (AU)" – strip the country suffix.
                var odooStateName = partner.StateId.Name;
                var parenthesisIndex = odooStateName.LastIndexOf('(');
                if (parenthesisIndex > 0)
                    odooStateName = odooStateName[..parenthesisIndex].TrimEnd();

                if (!statesByCountryId.TryGetValue(countryId.Value, out var states))
                {
                    states = await _stateProvinceService.GetStateProvincesByCountryIdAsync(countryId.Value, showHidden: true);
                    statesByCountryId[countryId.Value] = states;
                }

                var state = states.FirstOrDefault(s =>
                    string.Equals(s.Name, odooStateName, StringComparison.OrdinalIgnoreCase));
                stateProvinceId = state?.Id;
            }
        }

        var existingAddresses = await _branchService.GetAddressesByBranchIdAsync(branch.Id);
        var recordedAddressId = await _genericAttributeService.GetAttributeAsync<int>(branch, OdooConstants.BranchAddressIdAttribute);
        var address = SelectMaintainedAddress(existingAddresses, recordedAddressId);
        var changed = true;

        if (address is null)
        {
            address = new Address
            {
                FirstName = string.Empty,
                LastName = string.Empty,
                CreatedOnUtc = DateTime.UtcNow
            };
            ApplyPartnerToAddress(address, partner, countryId, stateProvinceId);

            await _addressService.InsertAddressAsync(address);
            await _branchService.InsertBranchAddressAsync(branch, address);

            await LogInfoAsync($"Created address for branch '{branch.Name}' (ID {branch.Id}).",
                eventId, "Branch", partner.Id, branch.Id);
        }
        else
        {
            var addressChanges = ApplyPartnerToAddress(address, partner, countryId, stateProvinceId);
            changed = addressChanges.Count > 0;

            if (changed)
            {
                await _addressService.UpdateAddressAsync(address);

                await LogInfoAsync($"Updated address of branch '{branch.Name}' (ID {branch.Id}): {string.Join(", ", addressChanges)}.",
                    eventId, "Branch", partner.Id, branch.Id);
            }
        }

        if (address.Id != recordedAddressId)
            await _genericAttributeService.SaveAttributeAsync(branch, OdooConstants.BranchAddressIdAttribute, address.Id);

        return changed;
    }

    private Task LogInfoAsync(string message, int eventId, string entityType, int? odooId, int? nopId) =>
        _odooLogService.InformationAsync(message, eventId, null, entityType, odooId, nopId);

    private Task LogWarningAsync(string message, int eventId, string entityType, int? odooId, int? nopId) =>
        _odooLogService.WarningAsync(message, eventId, null, entityType, odooId, nopId);

    /// <summary>
    /// Logs an error. With an exception, its details go to the full message, and what caused it is added to the message:
    /// the HTTP client's own text only says that the request failed.
    /// </summary>
    private Task LogErrorAsync(string message, int eventId, string entityType, int? odooId, int? nopId, Exception exception = null)
    {
        var cause = exception?.GetBaseException();
        if (cause != exception)
            message = $"{message} {cause.Message}";

        return _odooLogService.ErrorAsync(message, eventId, exception?.ToString(), entityType, odooId, nopId);
    }

    #endregion

    #region Methods

    /// <inheritdoc/>
    public async Task<BranchSyncResult> SyncAllBranchesAsync(int logEventId)
    {
        // Every Odoo partner handled — each company (as its head office) and each delivery address — is
        // counted exactly once (see SyncTally). Stores are only reported in the summary line.
        var tally = new SyncTally();
        var storesProcessed = 0;

        try
        {
            await LogInfoAsync("Starting branch sync across all Odoo stores.", logEventId, "Branch", null, null);

            // Pre-load country lookups; states are loaded lazily per country and cached.
            var allCountries = await _countryService.GetAllCountriesAsync(showHidden: true);
            var statesByCountryId = new Dictionary<int, IList<StateProvince>>();

            // Fetch all Odoo stores (estore.store) with their linked companies.
            var odooStores = await _odooApiService.FetchStoresAsync();
            if (odooStores.Count == 0)
            {
                const string msg = "No Odoo stores (estore.store) found. Branch sync skipped.";
                await LogWarningAsync(msg, logEventId, "Branch", null, null);
                return new BranchSyncResult(false, 0, 0, 0, msg);
            }

            await LogInfoAsync($"Found {odooStores.Count} Odoo store(s) to evaluate.", logEventId, "Branch", null, null);

            // A contact with an eStore address type is a delivery address the eStore made (a packname's, an extra
            // or a customer's), never a branch. Odoo refuses a request naming a field it does not have, so the type
            // is read only where the field exists. A failed check fails the run (outer catch) rather than create
            // branches from contacts it cannot tell apart.
            var readAddressType = await _odooApiService.HasFieldAsync("res.partner", OdooConstants.PartnerAddressTypeField);
            if (readAddressType)
                await LogInfoAsync(
                    $"Odoo contacts have {OdooConstants.PartnerAddressTypeField}: contacts marked with it are eStore delivery addresses and are not synced as branches.",
                    logEventId, "Branch", null, null);
            else
                await LogWarningAsync(
                    $"Odoo contacts have no {OdooConstants.PartnerAddressTypeField}: every delivery contact is synced as a branch.",
                    logEventId, "Branch", null, null);

            var storeAddressesSkipped = 0;

            foreach (var odooStore in odooStores)
            {
                try
                {
                    // Only active stores are synced (matches store sync policy).
                    if (!odooStore.Active)
                        continue;

                    // Resolve the mapped nopCommerce store id (populated by store sync).
                    var nopStoreId = await _storeMapService.GetNopStoreIdAsync(odooStore.Id);
                    if (nopStoreId is null)
                    {
                        await LogInfoAsync(
                            $"Odoo store '{odooStore.Name}' (ID {odooStore.Id}) is not mapped to a nopCommerce store (run store sync first). Skipping its branches.",
                            logEventId, "Branch", odooStore.Id, null);
                        continue;
                    }

                    var companyIds = odooStore.CompanyIds ?? new List<int>();
                    if (companyIds.Count == 0)
                    {
                        await LogInfoAsync(
                            $"Odoo store '{odooStore.Name}' (ID {odooStore.Id}) has no linked companies.",
                            logEventId, "Branch", odooStore.Id, null);
                        storesProcessed++;
                        continue;
                    }

                    await LogInfoAsync(
                        $"Processing Odoo store '{odooStore.Name}' (ID {odooStore.Id}) → nop store ID {nopStoreId.Value}; {companyIds.Count} company/companies.",
                        logEventId, "Branch", odooStore.Id, null);

                    // Existing branches for this store, keyed by CardCode (= Odoo partner id).
                    var existingBranches = await _branchService.GetAllBranchesByStoreIdAsync(nopStoreId.Value);
                    var branchesByCardCode = existingBranches
                        .Where(b => !string.IsNullOrEmpty(b.CardCode))
                        .GroupBy(b => b.CardCode)
                        .ToDictionary(g => g.Key, g => g.First());

                    // Each company (res.partner, type company) is an invoiceable Head Office: a top-level
                    // branch. Its delivery addresses (type delivery) are branches beneath it.
                    var companyPage = await _odooApiService.GetPartnersByIdsAsync(companyIds);
                    var companies = companyPage.Records;
                    await LogUnreadableContactsAsync(logEventId, companyPage, $"a company of Odoo store '{odooStore.Name}'", tally);

                    var returnedIds = companies.Select(c => c.Id).Concat(companyPage.Errors.Select(error => error.OdooId ?? 0));
                    foreach (var missingId in companyIds.Except(returnedIds))
                        await LogWarningAsync(
                            $"Odoo store '{odooStore.Name}' lists company {missingId}, which no longer exists in Odoo. Skipped.",
                            logEventId, "Branch", missingId, null);

                    foreach (var company in companies)
                    {
                        // The company itself, counted once as its head office.
                        var companyOutcome = SyncOutcome.Skipped;
                        Branch headOffice = null;
                        try
                        {
                            var headOfficeCode = company.Id.ToString();
                            branchesByCardCode.TryGetValue(headOfficeCode, out headOffice);

                            if (headOffice == null && !company.Active)
                            {
                                // Archived and never synced: nothing to create, and its addresses have no parent.
                                await LogInfoAsync(
                                    $"Odoo company '{company.Name}' (ID {company.Id}) is archived and has no head office in NOP. Skipped with its delivery addresses.",
                                    logEventId, "Branch", company.Id, null);
                                continue;
                            }

                            await NameUnnamedContactAsync(logEventId, company, headOffice, odooStore.Name);

                            if (headOffice == null)
                            {
                                headOffice = await CreateBranchAsync(logEventId, company, headOfficeCode, nopStoreId.Value, null, allCountries, statesByCountryId);
                                branchesByCardCode[headOfficeCode] = headOffice;
                                companyOutcome = SyncOutcome.Created;
                            }
                            else
                            {
                                // Also deactivates the head office when the company is archived in Odoo.
                                if (await UpdateBranchAsync(logEventId, headOffice, company, null, allCountries, statesByCountryId))
                                    companyOutcome = SyncOutcome.Updated;
                            }
                        }
                        catch (Exception ex)
                        {
                            await LogErrorAsync(
                                $"Failed to sync Odoo company '{company.Name}' (ID {company.Id}) as a head office: {ex.Message}",
                                logEventId, "Branch", company.Id, null, ex);
                        }
                        finally
                        {
                            tally.Add(companyOutcome);
                        }

                        // Its delivery addresses — only when a head office exists to parent them.
                        if (headOffice == null)
                            continue;

                        OdooRecordPage<OdooPartnerResponse> deliveryAddresses;
                        try
                        {
                            deliveryAddresses = await _odooApiService.GetDeliveryAddressesAsync(company.Id, readAddressType);
                        }
                        catch (Exception ex)
                        {
                            // Nothing was retrieved, so there is nothing to count.
                            await LogErrorAsync(
                                $"Failed to fetch delivery addresses of Odoo company '{company.Name}' (ID {company.Id}): {ex.Message}",
                                logEventId, "Branch", company.Id, null, ex);
                            continue;
                        }

                        await LogUnreadableContactsAsync(logEventId, deliveryAddresses, $"a delivery address of '{company.Name}'", tally);

                        foreach (var partner in deliveryAddresses.Records)
                        {
                            var outcome = SyncOutcome.Skipped;
                            try
                            {
                                var cardCode = partner.Id.ToString();
                                branchesByCardCode.TryGetValue(cardCode, out var existingBranch);

                                if (!IsBranchContact(partner))
                                {
                                    storeAddressesSkipped++;

                                    // Its name and address are a packname's or a customer's, so a branch made from
                                    // it before it was marked is only deactivated, never updated from it.
                                    if (existingBranch is { Active: true })
                                    {
                                        existingBranch.Active = false;
                                        await _branchService.UpdateBranchAsync(existingBranch);

                                        await LogWarningAsync(
                                            $"Deactivated branch '{existingBranch.Name}' (ID {existingBranch.Id}): Odoo contact {partner.Id} is an eStore delivery address ({partner.AddressType}), not a branch.",
                                            logEventId, "Branch", partner.Id, existingBranch.Id);
                                        outcome = SyncOutcome.Updated;
                                    }
                                    // else: not a branch, counted as skipped.
                                }
                                else if (existingBranch != null)
                                {
                                    await NameUnnamedContactAsync(logEventId, partner, existingBranch, company.Name);

                                    // Also deactivates the branch when the address is archived in Odoo, and
                                    // re-parents branches created before head offices existed.
                                    if (await UpdateBranchAsync(logEventId, existingBranch, partner, headOffice.Id, allCountries, statesByCountryId))
                                        outcome = SyncOutcome.Updated;
                                }
                                else if (partner.Active)
                                {
                                    await NameUnnamedContactAsync(logEventId, partner, null, company.Name);
                                    var newBranch = await CreateBranchAsync(logEventId, partner, cardCode, nopStoreId.Value, headOffice.Id, allCountries, statesByCountryId);
                                    branchesByCardCode[cardCode] = newBranch;
                                    outcome = SyncOutcome.Created;
                                }
                                // else: archived and never synced — nothing to create, counted as skipped.
                            }
                            catch (Exception ex)
                            {
                                await LogErrorAsync(
                                    $"Failed to sync delivery address '{partner.Name}' (Odoo ID {partner.Id}): {ex.Message}",
                                    logEventId, "Branch", partner.Id, null, ex);
                            }
                            finally
                            {
                                tally.Add(outcome);
                            }
                        }
                    }

                    storesProcessed++;
                }
                catch (Exception ex)
                {
                    await LogErrorAsync(
                        $"Failed to process Odoo store '{odooStore.Name}' (ID {odooStore.Id}): {ex.Message}",
                        logEventId, "Branch", odooStore.Id, null, ex);
                }
            }

            var result = new BranchSyncResult(true, tally.Created, tally.Updated, tally.Skipped, null);
            await LogInfoAsync(
                $"Branch sync complete: {storesProcessed} store(s) processed; {result.Processed} Odoo partner(s): {result.Created} created, {result.Updated} updated, {result.Skipped} skipped; {storeAddressesSkipped} eStore delivery address(es) not synced as branches.",
                logEventId, "Branch", null, null);

            return result;
        }
        catch (Exception ex)
        {
            await LogErrorAsync($"Branch sync failed: {ex.Message}", logEventId, "Branch", null, null, ex);
            return new BranchSyncResult(false, tally.Created, tally.Updated, tally.Skipped, ex.Message);
        }
    }

    #endregion
}
