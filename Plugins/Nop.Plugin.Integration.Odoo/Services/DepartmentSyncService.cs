using Nop.Plugin.CW.Core.Domain.MultiStores;
using Nop.Plugin.CW.Core.Services.Customers;
using Nop.Plugin.CW.Core.Services.MultiStores;
using Nop.Plugin.Integration.Odoo.Models.Responses;

namespace Nop.Plugin.Integration.Odoo.Services;

/// <summary>
/// Creates/updates a CW.Core <see cref="Department"/> (and its <c>DEP_</c> customer role) for each
/// active Odoo <c>estore.department</c>, and deactivates the NOP department of an archived one.
///
/// Rules:
///   - resolve the parent nop store from <c>store_id</c> via <see cref="IOdooStoreMapService"/>
///     (run store sync first); skip store-less departments,
///   - archived in Odoo → deactivate the matching NOP department (never create one), unless another Odoo department
///     of the same store and name is active: both are the same department in nop, and the active one decides,
///   - match an existing department by (StoreId, Name); rename in Odoo creates a new one,
///   - reuse CW.Core's <see cref="ICustomerOverrideService.SaveDepartmentCustomerRole"/> +
///     <see cref="IMultiStoreService"/> — the DEP_ role naming and cache logic are NOT duplicated,
///   - a department and its role are written only when the name, the active flag or the role differs; an
///     unchanged department is counted skipped. The role check (missing, or not named as CW.Core names it) mirrors
///     the conditions of <see cref="ICustomerOverrideService.SaveDepartmentCustomerRole"/>: if that method ever
///     repairs more, this check must follow, or the sync skips the repair.
/// </summary>
public class DepartmentSyncService : IDepartmentSyncService
{
    #region Fields

    private readonly IOdooApiService _odooApiService;
    private readonly IOdooLogService _odooLogService;
    private readonly IOdooStoreMapService _storeMapService;
    private readonly ICustomerOverrideService _customerOverrideService;
    private readonly IMultiStoreService _multiStoreService;

    #endregion

    #region Ctor

    public DepartmentSyncService(
        IOdooApiService odooApiService,
        IOdooLogService odooLogService,
        IOdooStoreMapService storeMapService,
        ICustomerOverrideService customerOverrideService,
        IMultiStoreService multiStoreService)
    {
        _odooApiService = odooApiService;
        _odooLogService = odooLogService;
        _storeMapService = storeMapService;
        _customerOverrideService = customerOverrideService;
        _multiStoreService = multiStoreService;
    }

    #endregion

    #region Utilities

    /// <summary>
    /// Brings an active Odoo department's name onto the matching nop department and makes it active.
    /// </summary>
    /// <param name="department">The nop department matched by store and name</param>
    /// <param name="name">The Odoo department's name, trimmed</param>
    /// <returns>What changed, in order: "name" (a change of case counts), "active"; empty when nothing did</returns>
    internal static IList<string> ApplyOdooToDepartment(Department department, string name)
    {
        var changes = new List<string>();

        if (!string.Equals(department.Name, name, StringComparison.Ordinal))
        {
            department.Name = name;
            changes.Add("name");
        }

        if (!department.Active)
        {
            department.Active = true;
            changes.Add("active");
        }

        return changes;
    }

    /// <summary>
    /// The name an Odoo department has in nop, trimmed; null when Odoo sends none
    /// </summary>
    private static string NameOf(OdooDepartmentResponse odooDept) => (odooDept.Name ?? odooDept.DisplayName)?.Trim();

    /// <summary>
    /// Finds the active Odoo department that is the same department in nop as an archived one: same store, same name.
    /// Names are compared as <see cref="MultiStoreServiceExtensions.GetDepartmentByStoreAndNameAsync"/> compares them.
    /// </summary>
    /// <param name="odooDepartments">Every department Odoo sent</param>
    /// <param name="archived">The archived department, with a store</param>
    /// <returns>The active department; null when there is none</returns>
    private static OdooDepartmentResponse FindActiveNamesake(IList<OdooDepartmentResponse> odooDepartments, OdooDepartmentResponse archived) =>
        odooDepartments.FirstOrDefault(other => other.Active
            && other.Store?.Id == archived.Store.Id
            && string.Equals(NameOf(other), NameOf(archived), StringComparison.OrdinalIgnoreCase));

    #endregion

    #region Methods

    /// <inheritdoc/>
    public async Task<DepartmentSyncResult> SyncDepartmentsAsync(int logEventId)
    {
        // Every retrieved estore.department is counted exactly once (see SyncTally).
        var tally = new SyncTally();

        var odooDepartments = await _odooApiService.FetchDepartmentsAsync();
        if (odooDepartments.Count == 0)
        {
            await _odooLogService.WarningAsync("No Odoo departments (estore.department) found. Department sync skipped.", logEventId, entityType: "Department");
            return new DepartmentSyncResult(0, 0, 0);
        }

        await _odooLogService.InformationAsync($"Found {odooDepartments.Count} Odoo department(s) to sync.", logEventId, entityType: "Department");

        foreach (var odooDept in odooDepartments)
        {
            var outcome = SyncOutcome.Skipped;
            try
            {
                // The parent store many2one is authoritative (the dept name is NOT a routing key).
                if (odooDept.Store is null)
                {
                    await _odooLogService.WarningAsync(
                        $"Odoo department '{odooDept.Name}' (ID {odooDept.Id}) has no store set. Skipping.",
                        logEventId, entityType: "Department", odooEntityId: odooDept.Id);
                    continue;
                }

                var nopStoreId = await _storeMapService.GetNopStoreIdAsync(odooDept.Store.Id);
                if (nopStoreId is null)
                {
                    await _odooLogService.WarningAsync(
                        $"Odoo department '{odooDept.Name}' (ID {odooDept.Id}) → Odoo store {odooDept.Store.Id} is not mapped to a nopCommerce store (run store sync first). Skipping.",
                        logEventId, entityType: "Department", odooEntityId: odooDept.Id);
                    continue;
                }

                var name = NameOf(odooDept);
                if (string.IsNullOrWhiteSpace(name))
                {
                    await _odooLogService.WarningAsync(
                        $"Odoo department (ID {odooDept.Id}) has no name. Skipping.",
                        logEventId, entityType: "Department", odooEntityId: odooDept.Id);
                    continue;
                }

                // Match an existing department by (StoreId, Name).
                var existing = await _multiStoreService.GetDepartmentByStoreAndNameAsync(nopStoreId.Value, name);

                // Archived in Odoo: deactivate the matching NOP department; never create one.
                if (!odooDept.Active)
                {
                    var activeNamesake = FindActiveNamesake(odooDepartments, odooDept);
                    if (activeNamesake != null)
                    {
                        await _odooLogService.InformationAsync(
                            $"Odoo department '{name}' (ID {odooDept.Id}) is archived, but Odoo department {activeNamesake.Id} has the same name and is active, and the NOP department follows that one. Skipped.",
                            logEventId, entityType: "Department", odooEntityId: odooDept.Id, nopEntityId: existing?.Id);
                    }
                    else if (existing is { Active: true })
                    {
                        existing.Active = false;
                        await _multiStoreService.UpdateDepartmentAsync(existing);

                        await _odooLogService.InformationAsync(
                            $"Deactivated department '{existing.Name}' (ID {existing.Id}, store {nopStoreId.Value}) — archived in Odoo (department {odooDept.Id}).",
                            logEventId, entityType: "Department", odooEntityId: odooDept.Id, nopEntityId: existing.Id);
                        outcome = SyncOutcome.Updated;
                    }
                    else
                    {
                        await _odooLogService.InformationAsync(
                            $"Odoo department '{name}' (ID {odooDept.Id}) is archived and has no active NOP department. Skipped.",
                            logEventId, entityType: "Department", odooEntityId: odooDept.Id);
                    }
                    continue;
                }

                if (existing != null)
                {
                    var role = await _customerOverrideService.GetCustomerRoleByIdAsync(existing.CustomerRoleId ?? 0);
                    var changes = ApplyOdooToDepartment(existing, name);
                    var departmentChanged = changes.Count > 0;

                    // Read after the name is applied, so a renamed department's role counts as misnamed
                    var roleMissing = role == null;
                    var roleMisnamed = role != null && role.Name != _customerOverrideService.DepartmentCustomerRoleName(existing);
                    if (roleMissing)
                        changes.Add("customer role recreated");
                    else if (roleMisnamed)
                        changes.Add("customer role renamed");

                    if (changes.Count == 0)
                    {
                        await _odooLogService.InformationAsync(
                            $"Department '{existing.Name}' (ID {existing.Id}, store {nopStoreId.Value}) is unchanged.",
                            logEventId, entityType: "Department", odooEntityId: odooDept.Id, nopEntityId: existing.Id);
                        continue;
                    }

                    // Keeps the DEP_{storeId}_{name} role in sync (CW.Core owns this logic)
                    if (roleMissing || roleMisnamed)
                        await _customerOverrideService.SaveDepartmentCustomerRole(existing);

                    // A recreated role's id is stored on the department
                    if (departmentChanged || roleMissing)
                        await _multiStoreService.UpdateDepartmentAsync(existing);

                    await _odooLogService.InformationAsync(
                        $"Updated department '{existing.Name}' (ID {existing.Id}, store {nopStoreId.Value}) from Odoo department {odooDept.Id}: {string.Join(", ", changes)}.",
                        logEventId, entityType: "Department", odooEntityId: odooDept.Id, nopEntityId: existing.Id);
                    outcome = SyncOutcome.Updated;
                }
                else
                {
                    var department = new Department
                    {
                        StoreId = nopStoreId.Value,
                        Name = name,
                        Active = odooDept.Active
                    };

                    // Creates the DEP_ customer role and sets department.CustomerRoleId (CW.Core logic).
                    await _customerOverrideService.SaveDepartmentCustomerRole(department);
                    await _multiStoreService.InsertDepartmentAsync(department);

                    await _odooLogService.InformationAsync(
                        $"Created department '{department.Name}' (ID {department.Id}, store {nopStoreId.Value}, role {department.CustomerRoleId}) from Odoo department {odooDept.Id}.",
                        logEventId, entityType: "Department", odooEntityId: odooDept.Id, nopEntityId: department.Id);
                    outcome = SyncOutcome.Created;
                }
            }
            catch (Exception ex)
            {
                await _odooLogService.ErrorAsync(
                    $"Error syncing Odoo department {odooDept.Id} ('{odooDept.Name}'): {ex.Message}",
                    logEventId, fullMessage: ex.ToString(), entityType: "Department", odooEntityId: odooDept.Id);
            }
            finally
            {
                tally.Add(outcome);
            }
        }

        var result = new DepartmentSyncResult(tally.Created, tally.Updated, tally.Skipped);
        await _odooLogService.InformationAsync(
            $"Department sync complete: {result.Created} created, {result.Updated} updated, {result.Skipped} skipped, {result.Processed} processed.",
            logEventId, entityType: "Department");

        return result;
    }

    #endregion
}
