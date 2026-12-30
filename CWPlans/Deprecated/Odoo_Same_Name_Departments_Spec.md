# An archived department must not switch off an active one of the same name (P40) — spec

**Date:** 2026-12-30. **Tier 2.** **Status:** approved and applied on 2026-12-30; the dev-site run (§7) passed the same day. **Open item:** P40 of the plugin reference (§7).
**Version:** the plugin stays at `2026_12_23_DATA_2.6`. There is nothing to install: build and restart are enough.

**How to read the changes (§5).** Five changes in one file. The numbers are the apply order, from the bottom of the file to the top, so no block moves the lines of the next.
Every block is **REPLACE**: the lines under FIND go, and the lines under WITH take their place. They go together: the file does not compile until all five are in.

---

## 1. What is wrong today

nop finds a department by its **store and name**. So two Odoo departments with the same name in one store, one archived and one active, are **one department in nop**. This is what you get when staff
archive "Nursing" and later create a new "Nursing".

The department sync handles each Odoo department on its own, in the order Odoo sends them:

| Odoo lists | What the sync does at every run | nop department at the end |
|---|---|---|
| active, then archived | nothing (or switches it on), then switches it **off** | **off** |
| archived, then active | switches it off, then on again | on, after two needless saves |

So with the first order, the department is off after every sync, although Odoo has an active one.

**What it costs while the department is off:**

- **Its people lose the products restricted to it.** When somebody orders for a packname of that department, the shop no longer shows them: CW.Core gives a packname no role for an inactive department (`CustomerOverrideService.GetDepartmentRoleIdAsync`).
- **A product newly given only to it is hidden**, with a warning at every sync (reference §17). One that also has another department is shown to that one only.
- It cannot be chosen for a packname, in the Excel import or on the registration form.

**How sure this is.** Reproduced with unit tests: 9 of the 16 new cases fail on today's code. It has **not** been seen on a real Odoo. I do not know if the addon lets a store have two departments with the same name,
or in which order Odoo sends them. No department on the dev site is affected today.

## 2. What changes

**An archived Odoo department no longer touches the nop department when another Odoo department of the same store and name is active.** It is counted as *Skipped*, and the log says which active department decides.

- The order in Odoo no longer matters, and nothing is saved needlessly.
- A department that is off today because of this comes back at the next department sync. The product sync after it gives the department its hidden products.
- An archived department without an active one of the same name is switched off, as today.

**The two are one department in nop, so the new one takes over the old one's people and products.** A packname in the old "Nursing" is in the new one. A product that Odoo still gives only to the archived "Nursing" is
shown to the same people as before. This follows from the match by name and does not change here. If the new department is meant for other people, it needs another name.

## 3. Why this way

- **Look for the active one, do not sort the list.** Handling the archived ones first would also end well, but it would switch the department off and on at every run. For that moment its people would lose their products, and
  if the active one then failed, the department would stay off.
- **Compare Odoo's store and name, as the match in nop does:** without spaces around the name, and upper and lower case the same. One nop store belongs to one Odoo store only (a unique index), so comparing the Odoo store is enough.
- **Not a link by Odoo id.** Keeping the Odoo id of each nop department would tell the two apart and would also follow a renamed department. It needs a table, an update and a first match of the departments that exist. That is too much
  for this case, and the match by store and name is the design until now.

## 4. Checked

- **Other callers.** `SyncDepartmentsAsync` is the only place that switches departments on or off from Odoo. The product sync only reads them; it finds the department by store and name too, and one new test fixes what it does here.
- **Orders** are not affected. An order sends Odoo the department's *name*, as before, so Odoo cannot tell from it which of two departments of the same name is meant. I do not know what the addon does with that.
- **Stores and branches** do not have this defect. An archived store is only logged, and branches are matched by card code, not by name.
- The new methods are private and no constructor changes, so the registration stays as it is. No setting, language resource, view or table changes.
- **Build and tests** in a scratch copy of the repository: it builds, and the whole suite passes in one run, 2,661 tests (2,645 before, 16 new). Five deliberate mistakes, tried one at a time, each made tests fail.
- **Independent review:** one, by a reviewer who had not seen it being written. It found no defect in the code or the design. Its corrections to the dev-site run and to the text, and one more test case, are in this version.


### 4.1 Limits

- **Two *active* departments whose names differ only in upper and lower case** ("Staff" and "STAFF") still rename the nop department at every run. Nobody loses access, but every sync saves it twice. This is as today; it is put right in Odoo, by renaming one.
- **If the sync of the active department fails**, the archived one is still skipped, so the nop department stays as it was until the next run.

## 5. Changes

All in `Plugins/Nop.Plugin.Integration.Odoo/Services/DepartmentSyncService.cs`.

### 1. The archived department looks for an active one

`Plugins/Nop.Plugin.Integration.Odoo/Services/DepartmentSyncService.cs`

**REPLACE**, line 137.

**FIND**

```csharp
                    if (existing is { Active: true })
```

**WITH**

```csharp
                    var activeNamesake = FindActiveNamesake(odooDepartments, odooDept);
                    if (activeNamesake != null)
                    {
                        await _odooLogService.InformationAsync(
                            $"Odoo department '{name}' (ID {odooDept.Id}) is archived, but Odoo department {activeNamesake.Id} has the same name and is active, and the NOP department follows that one. Skipped.",
                            logEventId, entityType: "Department", odooEntityId: odooDept.Id, nopEntityId: existing?.Id);
                    }
                    else if (existing is { Active: true })
```

### 2. The name

`Plugins/Nop.Plugin.Integration.Odoo/Services/DepartmentSyncService.cs`

**REPLACE**, line 122.

**FIND**

```csharp
                var name = (odooDept.Name ?? odooDept.DisplayName)?.Trim();
```

**WITH**

```csharp
                var name = NameOf(odooDept);
```

### 3. The two helpers

`Plugins/Nop.Plugin.Integration.Odoo/Services/DepartmentSyncService.cs`

**REPLACE**, lines 77–80. The end of `ApplyOdooToDepartment` and of the `Utilities` region.

**FIND**

```csharp
        return changes;
    }

    #endregion
```

**WITH**

```csharp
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
```

### 4. The class remarks

`Plugins/Nop.Plugin.Integration.Odoo/Services/DepartmentSyncService.cs`

**REPLACE**, line 14. Only the comment changes.

**FIND**

```csharp
///   - archived in Odoo → deactivate the matching NOP department (never create one),
```

**WITH**

```csharp
///   - archived in Odoo → deactivate the matching NOP department (never create one), unless another Odoo department
///     of the same store and name is active: both are the same department in nop, and the active one decides,
```

### 5. The `using` line

`Plugins/Nop.Plugin.Integration.Odoo/Services/DepartmentSyncService.cs`

**REPLACE**, line 3.

**FIND**

```csharp
using Nop.Plugin.CW.Core.Services.MultiStores;
```

**WITH**

```csharp
using Nop.Plugin.CW.Core.Services.MultiStores;
using Nop.Plugin.Integration.Odoo.Models.Responses;
```

## 6. Unit tests

Claude puts these in `Tests/CW.Tests` together with the change. Before it, 9 of them fail and would break the suite.

| Test | Today |
|---|---|
| **`DepartmentSyncSameNameTests`** (new, 15 cases) | |
| An active department stays on and nothing is written (both orders: 2 cases) | Fails |
| A department switched off earlier comes back and stays (both orders: 2 cases) | Fails with the archived one last |
| A new department is created on and stays on (both orders: 2 cases) | Fails with the archived one last |
| The names are compared as the match in nop does (case, spaces: 2 cases) | Fails |
| The display name counts when there is no name (the active or the archived one: 2 cases) | Fails |
| An active department that failed is not switched off by the archived one | Fails |
| An archived department alone is switched off | Passes |
| Two archived departments of one name switch it off once | Passes |
| An active department of another store, or of none, does not keep it on (2 cases) | Passes |
| **`ProductSyncDepartmentTests`** (one more case) | |
| An archived department whose name an active one has gives the same department | Passes |

The code is in the appendix.

## 7. Dev-site run

Against the stand-in for Odoo (`CWPlans/TestData/OdooStandIn/`, not in git). Only **department** syncs are run, so no product changes. The department is Summit's *Members* (Odoo 19, nop 19, store 5). A second Odoo department 21,
also *Members* of Summit, is added to the stand-in's data, **after** 19 in the list.

**Setup:** copy `data.json`; note the departments and their roles; switch off the task *Odoo: send orders and read their status*; point *Odoo › Settings* at the stand-in.

| # | Step | Expected |
|---|---|---|
| T0 | Department sync, before 21 is added | 6 skipped |
| T1 | Add 21, archived (the record below). Sync (active first, archived last: the defect) | 19 stays on. 7 skipped, none updated. The log says 21 is archived and follows 19 |
| T2 | `d19 active=false`, `d21 active=true`. Sync (archived first) | nop department 19 stays on. 7 skipped, none updated |
| T3 | `d19 active=true`, `d21 active=false`. Switch nop's *Members* off on Manage Store and change nothing else there. Sync twice | On again: 1 updated, 6 skipped. The second sync skips 7 |
| T4 | `d19 active=false`. Sync | Off: 1 updated, 6 skipped |
| T5 | `d21 active=true`. Sync | On again: 1 updated, 6 skipped |

The commands are `perl change.pl d19 active=false`, and so on. `change.pl` cannot add a record, so in T1 this one goes into `departments` in `data.json`, after 19:

```json
{"id":21,"name":"Members","display_name":"Members","active":false,"store_id":[2,"store"],"sequence":10,"estore_sync_revision":1}
```

**Undo:** put `data.json` back, run the department sync, check that the departments and roles are as noted, and put the Odoo address and the task back.
**Left behind:** Sync Log lines, and one line in nop's activity log for the edit in T3. No product, order or e-mail is touched. *Members* is off from the edit in T3 to its first sync, and from T4 to T5. If the run
stops early, check that it is on.

**On the new staging** (this does not hold up the change): look whether a store has two departments with the same name, and whether Odoo lets you create one. If it does, ask the Odoo team which one an order's department name means.

## 8. When it lands

- Reference §7: close P40, and correct O6: a product keeps an inactive department, but the packnames of that department stop seeing it. The same correction in `Odoo_Integration_Guide.md`, line 220. Reference §11.1: add the rule. Reference §6: add the test class.
- The next-chat starter: P40 closed, and the look on the new staging.
- Move this spec to `CWPlans/Deprecated/`.

## Appendix: the test code

**`Tests/CW.Tests/Integration.Odoo/ProductSyncDepartmentTests.cs`** — one more test, after `Two_departments_of_the_same_name_are_one_in_nop`:

```csharp
    [Test]
    public async Task An_archived_department_whose_name_an_active_one_has_gives_the_same_department()
    {
        _odooDepartments.Add(new OdooDepartmentResponse { Id = 22, Name = "Staff", Active = false, Store = new Many2One { Id = 2, Name = "Summit" } });
        _jacket.DepartmentIds = [22];

        await RunAsync();

        Roles.Should().Equal(17);
        _warnings.Should().BeEmpty();
        _attributes[MarkerKey].Should().Be(Synced);
    }
```

**`Tests/CW.Tests/Integration.Odoo/DepartmentSyncSameNameTests.cs`** — new file:

```csharp
using AwesomeAssertions;
using Moq;
using Nop.Core;
using Nop.Core.Domain.Customers;
using Nop.Plugin.CW.Core.Domain.MultiStores;
using Nop.Plugin.CW.Core.Services.Customers;
using Nop.Plugin.CW.Core.Services.MultiStores;
using Nop.Plugin.Integration.Odoo.Models.Responses;
using Nop.Plugin.Integration.Odoo.Services;
using NUnit.Framework;

namespace CW.Tests.Integration.Odoo;

/// <summary>
/// nop finds a department by its store and name, so an archived Odoo department and an active one with the same name are one
/// department in nop. The active one decides, whatever order Odoo lists them in
/// </summary>
[TestFixture]
public class DepartmentSyncSameNameTests
{
    private const int NopStoreId = 3;
    private const int OdooStoreId = 30;
    private const int OtherNopStoreId = 5;
    private const int OtherOdooStoreId = 50;

    private Mock<IOdooApiService> _api = null!;
    private Mock<IOdooStoreMapService> _storeMap = null!;
    private Mock<ICustomerOverrideService> _customers = null!;
    private Mock<IMultiStoreService> _multiStore = null!;
    private List<Department> _nop = null!;
    private List<string> _messages = null!;
    private List<string> _errors = null!;

    [SetUp]
    public void SetUp()
    {
        _api = new Mock<IOdooApiService>();
        _storeMap = new Mock<IOdooStoreMapService>();
        _customers = new Mock<ICustomerOverrideService>();
        _multiStore = new Mock<IMultiStoreService>();
        _nop = new List<Department>();
        _messages = new List<string>();
        _errors = new List<string>();

        _storeMap.Setup(s => s.GetNopStoreIdAsync(OdooStoreId)).ReturnsAsync(NopStoreId);
        _storeMap.Setup(s => s.GetNopStoreIdAsync(OtherOdooStoreId)).ReturnsAsync(OtherNopStoreId);

        _customers.Setup(c => c.DepartmentCustomerRoleName(It.IsAny<Department>())).Returns((Department d) => RoleName(d));
        _customers.Setup(c => c.GetCustomerRoleByIdAsync(It.IsAny<int>()))
            .ReturnsAsync((int id) => _nop.Where(d => d.CustomerRoleId == id).Select(d => new CustomerRole { Id = id, Name = RoleName(d) }).FirstOrDefault());

        _multiStore.Setup(m => m.GetDepartmentsByStoreIdAsync(It.IsAny<int>(), It.IsAny<string>(), It.IsAny<int>(), It.IsAny<int>()))
            .ReturnsAsync((int storeId, string _, int _, int _) =>
                new PagedList<Department>(_nop.Where(d => d.StoreId == storeId).ToList(), 0, int.MaxValue));
        _multiStore.Setup(m => m.InsertDepartmentAsync(It.IsAny<Department>()))
            .Callback((Department d) => { d.Id = 100 + _nop.Count; d.CustomerRoleId = d.Id; _nop.Add(d); })
            .Returns(Task.CompletedTask);
    }

    private static string RoleName(Department department) => $"DEP_{department.StoreId}_{department.Name}";

    private Task<DepartmentSyncResult> SyncAsync(params OdooDepartmentResponse[] departments)
    {
        _api.Setup(a => a.FetchDepartmentsAsync()).ReturnsAsync(departments.ToList());

        var log = new Mock<IOdooLogService>();
        log.Setup(l => l.InformationAsync(It.IsAny<string>(), It.IsAny<int>(), It.IsAny<string>(), It.IsAny<string>(), It.IsAny<int?>(), It.IsAny<int?>()))
            .Callback((string message, int _, string _, string _, int? _, int? _) => _messages.Add(message))
            .Returns(Task.CompletedTask);
        log.Setup(l => l.ErrorAsync(It.IsAny<string>(), It.IsAny<int>(), It.IsAny<string>(), It.IsAny<string>(), It.IsAny<int?>(), It.IsAny<int?>()))
            .Callback((string message, int _, string _, string _, int? _, int? _) => _errors.Add(message))
            .Returns(Task.CompletedTask);

        return new DepartmentSyncService(_api.Object, log.Object, _storeMap.Object, _customers.Object, _multiStore.Object).SyncDepartmentsAsync(1);
    }

    private static OdooDepartmentResponse Active(int id, string name = "Nursing", int? storeId = OdooStoreId) => Odoo(id, name, storeId, true);

    private static OdooDepartmentResponse Archived(int id, string name = "Nursing", int? storeId = OdooStoreId) => Odoo(id, name, storeId, false);

    private static OdooDepartmentResponse Odoo(int id, string name, int? storeId, bool active) => new()
    {
        Id = id,
        Name = name,
        Active = active,
        Store = storeId is int store ? new Many2One { Id = store, Name = "Store" } : null
    };

    private Department NopHas(bool active, int storeId = NopStoreId)
    {
        var department = new Department { Id = 9 + _nop.Count, StoreId = storeId, Name = "Nursing", Active = active, CustomerRoleId = 41 + _nop.Count };
        _nop.Add(department);
        return department;
    }

    private void SavedTimes(int times) =>
        _multiStore.Verify(m => m.UpdateDepartmentAsync(It.IsAny<Department>()), Times.Exactly(times));

    [TestCase(true)]
    [TestCase(false)]
    public async Task An_active_department_stays_on_and_nothing_is_written(bool archivedLast)
    {
        var nursing = NopHas(active: true);

        var result = archivedLast ? await SyncAsync(Active(21), Archived(19)) : await SyncAsync(Archived(19), Active(21));

        nursing.Active.Should().BeTrue();
        SavedTimes(0);
        result.Should().Be(new DepartmentSyncResult(0, 0, 2));
        _messages.Should().ContainSingle(m => m.Contains("(ID 19)") && m.Contains("department 21"));
        _errors.Should().BeEmpty();
    }

    [TestCase(true)]
    [TestCase(false)]
    public async Task A_department_switched_off_earlier_comes_back_and_stays(bool archivedLast)
    {
        var nursing = NopHas(active: false);

        var result = archivedLast ? await SyncAsync(Active(21), Archived(19)) : await SyncAsync(Archived(19), Active(21));

        nursing.Active.Should().BeTrue();
        SavedTimes(1);
        result.Should().Be(new DepartmentSyncResult(0, 1, 1));
    }

    [TestCase(true)]
    [TestCase(false)]
    public async Task A_new_department_is_created_on_and_stays_on(bool archivedLast)
    {
        var result = archivedLast ? await SyncAsync(Active(21), Archived(19)) : await SyncAsync(Archived(19), Active(21));

        _nop.Should().ContainSingle().Which.Active.Should().BeTrue();
        SavedTimes(0);
        result.Should().Be(new DepartmentSyncResult(1, 0, 1));
    }

    [TestCase("nursing")]
    [TestCase(" Nursing ")]
    public async Task The_names_are_compared_as_the_match_in_nop_does(string archivedName)
    {
        var nursing = NopHas(active: true);

        await SyncAsync(Active(21), Archived(19, archivedName));

        nursing.Active.Should().BeTrue();
        nursing.Name.Should().Be("Nursing");
        SavedTimes(0);
    }

    [TestCase(21)]
    [TestCase(19)]
    public async Task The_display_name_counts_when_there_is_no_name(int withoutName)
    {
        var nursing = NopHas(active: true);
        var departments = new[] { Active(21), Archived(19) };
        var unnamed = departments.Single(d => d.Id == withoutName);
        unnamed.DisplayName = unnamed.Name;
        unnamed.Name = null;

        await SyncAsync(departments);

        nursing.Active.Should().BeTrue();
        SavedTimes(0);
    }

    [Test]
    public async Task An_active_department_that_failed_is_not_switched_off_by_the_archived_one()
    {
        var nursing = NopHas(active: true);
        _customers.Setup(c => c.GetCustomerRoleByIdAsync(It.IsAny<int>())).ThrowsAsync(new InvalidOperationException("database"));

        await SyncAsync(Active(21), Archived(19));

        _errors.Should().ContainSingle();
        nursing.Active.Should().BeTrue();
        SavedTimes(0);
    }

    [Test]
    public async Task An_archived_department_alone_is_switched_off()
    {
        var nursing = NopHas(active: true);

        var result = await SyncAsync(Active(22, "Admin"), Archived(19));

        nursing.Active.Should().BeFalse();
        SavedTimes(1);
        result.Should().Be(new DepartmentSyncResult(1, 1, 0));
    }

    [Test]
    public async Task Two_archived_departments_of_one_name_switch_it_off_once()
    {
        var nursing = NopHas(active: true);

        var result = await SyncAsync(Archived(19), Archived(21));

        nursing.Active.Should().BeFalse();
        SavedTimes(1);
        result.Should().Be(new DepartmentSyncResult(0, 1, 1));
    }

    [TestCase(OtherOdooStoreId)]
    [TestCase(null)]
    public async Task An_active_department_of_another_store_or_none_does_not_keep_it_on(int? storeId)
    {
        var nursing = NopHas(active: true);
        var other = NopHas(active: true, OtherNopStoreId);

        await SyncAsync(Active(21, storeId: storeId), Archived(19));

        nursing.Active.Should().BeFalse();
        other.Active.Should().BeTrue();
        _errors.Should().BeEmpty();
    }
}
```
