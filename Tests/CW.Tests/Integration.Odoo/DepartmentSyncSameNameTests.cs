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
