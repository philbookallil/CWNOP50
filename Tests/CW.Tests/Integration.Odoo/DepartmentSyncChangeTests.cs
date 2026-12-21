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
/// The department sync writes a department or its customer role only when something differs, and names what changed;
/// an unchanged department is counted skipped, not updated
/// </summary>
[TestFixture]
public class DepartmentSyncChangeTests
{
    private const int NopStoreId = 3;
    private const int OdooStoreId = 30;

    private Mock<IOdooApiService> _api = null!;
    private Mock<IOdooLogService> _log = null!;
    private Mock<IOdooStoreMapService> _storeMap = null!;
    private Mock<ICustomerOverrideService> _customers = null!;
    private Mock<IMultiStoreService> _multiStore = null!;
    private List<string> _messages = null!;

    [SetUp]
    public void SetUp()
    {
        _api = new Mock<IOdooApiService>();
        _log = new Mock<IOdooLogService>();
        _storeMap = new Mock<IOdooStoreMapService>();
        _customers = new Mock<ICustomerOverrideService>();
        _multiStore = new Mock<IMultiStoreService>();
        _messages = new List<string>();

        _storeMap.Setup(s => s.GetNopStoreIdAsync(OdooStoreId)).ReturnsAsync(NopStoreId);
        _customers.Setup(c => c.DepartmentCustomerRoleName(It.IsAny<Department>()))
            .Returns((Department d) => $"DEP_{d.StoreId}_{d.Name}");
        _log.Setup(l => l.InformationAsync(It.IsAny<string>(), It.IsAny<int>(), It.IsAny<string>(), It.IsAny<string>(),
                It.IsAny<int?>(), It.IsAny<int?>()))
            .Callback((string message, int _, string _, string _, int? _, int? _) => _messages.Add(message))
            .Returns(Task.CompletedTask);
    }

    private DepartmentSyncService Service() =>
        new(_api.Object, _log.Object, _storeMap.Object, _customers.Object, _multiStore.Object);

    private void OdooHas(string name) =>
        _api.Setup(a => a.FetchDepartmentsAsync()).ReturnsAsync(new List<OdooDepartmentResponse>
        {
            new() { Id = 700, Name = name, Active = true, Store = new Many2One { Id = OdooStoreId, Name = "Store" } }
        });

    private void NopHas(Department department) =>
        _multiStore.Setup(m => m.GetDepartmentsByStoreIdAsync(NopStoreId, It.IsAny<string>(), It.IsAny<int>(), It.IsAny<int>()))
            .ReturnsAsync(new PagedList<Department>(new List<Department> { department }, 0, int.MaxValue));

    private void RoleIs(int id, string name) =>
        _customers.Setup(c => c.GetCustomerRoleByIdAsync(id)).ReturnsAsync(new CustomerRole { Id = id, Name = name });

    #region ApplyOdooToDepartment

    [Test]
    public void Apply_changes_nothing_on_an_equal_active_department()
    {
        var department = new Department { Name = "Nursing", Active = true };

        DepartmentSyncService.ApplyOdooToDepartment(department, "Nursing").Should().BeEmpty();
    }

    [Test]
    public void Apply_counts_a_change_of_case_as_a_name_change()
    {
        var department = new Department { Name = "nursing", Active = true };

        DepartmentSyncService.ApplyOdooToDepartment(department, "Nursing").Should().Equal("name");
        department.Name.Should().Be("Nursing");
    }

    [Test]
    public void Apply_reactivates_a_department_deactivated_earlier()
    {
        var department = new Department { Name = "Nursing", Active = false };

        DepartmentSyncService.ApplyOdooToDepartment(department, "Nursing").Should().Equal("active");
        department.Active.Should().BeTrue();
    }

    [Test]
    public void Apply_lists_name_before_active()
    {
        var department = new Department { Name = "NURSING", Active = false };

        DepartmentSyncService.ApplyOdooToDepartment(department, "Nursing").Should().Equal("name", "active");
    }

    #endregion

    #region SyncDepartmentsAsync

    [Test]
    public async Task An_unchanged_department_writes_nothing_and_counts_skipped()
    {
        OdooHas("Nursing");
        NopHas(new Department { Id = 9, StoreId = NopStoreId, Name = "Nursing", Active = true, CustomerRoleId = 41 });
        RoleIs(41, $"DEP_{NopStoreId}_Nursing");

        var result = await Service().SyncDepartmentsAsync(1);

        result.Should().Be(new DepartmentSyncResult(0, 0, 1));
        _customers.Verify(c => c.SaveDepartmentCustomerRole(It.IsAny<Department>()), Times.Never);
        _multiStore.Verify(m => m.UpdateDepartmentAsync(It.IsAny<Department>()), Times.Never);
        _messages.Should().Contain(m => m.Contains("is unchanged"));
    }

    [Test]
    public async Task A_misnamed_role_is_saved_and_the_department_is_not()
    {
        OdooHas("Nursing");
        NopHas(new Department { Id = 9, StoreId = NopStoreId, Name = "Nursing", Active = true, CustomerRoleId = 41 });
        RoleIs(41, "DEP_3_Old name");

        var result = await Service().SyncDepartmentsAsync(1);

        result.Should().Be(new DepartmentSyncResult(0, 1, 0));
        _customers.Verify(c => c.SaveDepartmentCustomerRole(It.Is<Department>(d => d.Id == 9)), Times.Once);
        _multiStore.Verify(m => m.UpdateDepartmentAsync(It.IsAny<Department>()), Times.Never);
        _messages.Should().Contain(m => m.EndsWith(": customer role renamed."));
    }

    [Test]
    public async Task A_missing_role_is_recreated_and_the_department_saved_with_it()
    {
        OdooHas("Nursing");
        NopHas(new Department { Id = 9, StoreId = NopStoreId, Name = "Nursing", Active = true, CustomerRoleId = null });

        var result = await Service().SyncDepartmentsAsync(1);

        result.Should().Be(new DepartmentSyncResult(0, 1, 0));
        _customers.Verify(c => c.SaveDepartmentCustomerRole(It.Is<Department>(d => d.Id == 9)), Times.Once);
        _multiStore.Verify(m => m.UpdateDepartmentAsync(It.Is<Department>(d => d.Id == 9)), Times.Once);
        _messages.Should().Contain(m => m.EndsWith(": customer role recreated."));
    }

    [Test]
    public async Task A_renamed_department_saves_both_and_logs_the_fields()
    {
        OdooHas("Nursing");
        NopHas(new Department { Id = 9, StoreId = NopStoreId, Name = "nursing", Active = true, CustomerRoleId = 41 });
        RoleIs(41, $"DEP_{NopStoreId}_nursing");

        var result = await Service().SyncDepartmentsAsync(1);

        result.Should().Be(new DepartmentSyncResult(0, 1, 0));
        _customers.Verify(c => c.SaveDepartmentCustomerRole(It.Is<Department>(d => d.Name == "Nursing")), Times.Once);
        _multiStore.Verify(m => m.UpdateDepartmentAsync(It.Is<Department>(d => d.Name == "Nursing")), Times.Once);
        _messages.Should().Contain(m => m.EndsWith(": name, customer role renamed."));
    }

    [Test]
    public async Task A_reactivated_department_is_saved_and_its_matching_role_is_not()
    {
        OdooHas("Nursing");
        NopHas(new Department { Id = 9, StoreId = NopStoreId, Name = "Nursing", Active = false, CustomerRoleId = 41 });
        RoleIs(41, $"DEP_{NopStoreId}_Nursing");

        var result = await Service().SyncDepartmentsAsync(1);

        result.Should().Be(new DepartmentSyncResult(0, 1, 0));
        _customers.Verify(c => c.SaveDepartmentCustomerRole(It.IsAny<Department>()), Times.Never);
        _multiStore.Verify(m => m.UpdateDepartmentAsync(It.Is<Department>(d => d.Active)), Times.Once);
        _messages.Should().Contain(m => m.EndsWith(": active."));
    }

    #endregion
}
