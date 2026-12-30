using AwesomeAssertions;
using Moq;
using Nop.Core;
using Nop.Core.Caching;
using Nop.Core.Configuration;
using Nop.Core.Domain.Catalog;
using Nop.Core.Domain.Security;
using Nop.Core.Infrastructure;
using Nop.Data;
using Nop.Plugin.CW.Core.Domain.MultiStores;
using Nop.Plugin.CW.Core.Services.Customers;
using Nop.Plugin.CW.Core.Services.MultiStores;
using Nop.Plugin.CW.Core.Services.PackNames;
using Nop.Plugin.CW.Core.Services.Security;
using Nop.Plugin.Integration.Odoo.Models.Responses;
using Nop.Plugin.Integration.Odoo.Services;
using Nop.Services.Stores;
using NUnit.Framework;

namespace CW.Tests.Integration.Odoo;

/// <summary>
/// A product Odoo gives to departments is never shown to everyone because CW.Core refused them. The access rules are CW.Core's
/// own service over lists, so a change of its rules reaches these tests.
/// </summary>
[TestFixture]
public class ProductSyncDepartmentTests : ProductSyncRunTestsBase
{
    private const string Synced = "17|2026-11-30 01:50:16|tax 10% ex>inc category 6|1 variants DB55DA3FC309";
    private const int OtherRole = 3;

    private List<Department> _departments = null!;
    private List<AclRecord> _records = null!;

    [SetUp]
    public void DepartmentsAndAccess()
    {
        Singleton<AppSettings>.Instance ??= new AppSettings([new CacheConfig()]);

        _odooDepartments =
        [
            new OdooDepartmentResponse { Id = 20, Name = "Staff", Active = true, Store = new Many2One { Id = 2, Name = "Summit" } },
            new OdooDepartmentResponse { Id = 21, Name = "Grounds", Active = false, Store = new Many2One { Id = 2, Name = "Summit" } },
            new OdooDepartmentResponse { Id = 30, Name = "Council staff", Active = true, Store = new Many2One { Id = 3, Name = "Coastal" } }
        ];
        _departments =
        [
            new Department { Id = 120, StoreId = 5, Name = "Staff", Active = true, CustomerRoleId = 17 },
            new Department { Id = 121, StoreId = 5, Name = "Grounds", Active = false, CustomerRoleId = 18 },
            new Department { Id = 130, StoreId = 4, Name = "Council staff", Active = true, CustomerRoleId = 19 }
        ];
        _records = [];
        _nopStoreIds[3] = 4;

        var multiStores = new Mock<IMultiStoreService>();
        multiStores.Setup(m => m.GetDepartmentsByStoreIdAsync(It.IsAny<int>(), It.IsAny<string>(), It.IsAny<int>(), It.IsAny<int>()))
            .ReturnsAsync((int storeId, string name, int _, int _) => new PagedList<Department>(
                _departments.Where(d => d.StoreId == storeId && d.Name.Contains(name)).ToList(), 0, int.MaxValue));
        _multiStores = multiStores.Object;

        // The jacket is on Odoo store 2, nop store 5
        var storeMappings = new Mock<IStoreMappingService>();
        storeMappings.Setup(s => s.GetStoresIdsWithAccessAsync(It.IsAny<Product>())).ReturnsAsync([5]);
        _storeMappings = storeMappings.Object;

        var customers = new Mock<ICustomerOverrideService>();
        customers.Setup(c => c.GetDepartmentCustomerRoleIdsAsync())
            .ReturnsAsync(() => _departments.Where(d => d.CustomerRoleId.HasValue).Select(d => d.CustomerRoleId!.Value).ToHashSet());

        var records = new Mock<IRepository<AclRecord>>();
        records.Setup(r => r.Table).Returns(() => _records.AsQueryable());
        records.Setup(r => r.InsertAsync(It.IsAny<AclRecord>(), It.IsAny<bool>())).Callback((AclRecord record, bool _) => _records.Add(record));
        records.Setup(r => r.DeleteAsync(It.IsAny<AclRecord>(), It.IsAny<bool>())).Callback((AclRecord record, bool _) => _records.Remove(record));

        var departments = new Mock<IRepository<Department>>();
        departments.Setup(r => r.Table).Returns(() => _departments.AsQueryable());

        var database = new Mock<INopDataProvider>();
        database.Setup(d => d.UpdateEntityAsync(It.IsAny<Product>())).Callback((Product product) => _savedSubjectToAcl = product.SubjectToAcl);

        _acl = new AclOverrideService(new CatalogSettings(), customers.Object, database.Object, records.Object,
            Mock.Of<IStaticCacheManager>(), new Lazy<IWorkContext>(Mock.Of<IWorkContext>), departments.Object, _storeMappings,
            new Lazy<IPackNameCatalogGate>(Mock.Of<IPackNameCatalogGate>));
    }

    private Product Jacket => _products.Single();

    private int[] Roles => _records.Select(r => r.CustomerRoleId).Order().ToArray();

    [TestCase(21, "Grounds", true)]
    [TestCase(21, "Grounds", false)]
    [TestCase(30, "Council staff", true)]
    [TestCase(30, "Council staff", false)]
    public async Task A_product_whose_only_department_is_refused_is_hidden_and_tried_again(int odooDepartment, string name, bool isNew)
    {
        if (!isNew)
            SyncedBefore();
        _jacket.DepartmentIds = [odooDepartment];

        await RunAsync();

        Jacket.SubjectToAcl.Should().BeTrue("Odoo restricts it, so it is not for everyone");
        _savedSubjectToAcl.Should().BeTrue("the shop reads the database");
        Roles.Should().BeEmpty();
        _attributes.GetValueOrDefault(MarkerKey).Should().NotBe(Synced);
        _warnings.Should().ContainSingle(line => line.Contains(name) && line.Contains("no department (hidden)") && line.Contains("retried next sync"));
        _information.Should().NotContain(line => line.Contains("Department ACL applied"));

        (await RunAsync()).Updated.Should().Be(1, "it is tried again");
        _savedSubjectToAcl.Should().BeTrue();
    }

    [Test]
    public async Task A_refused_department_that_becomes_active_is_given_at_the_next_run()
    {
        _jacket.DepartmentIds = [21];
        await RunAsync();

        _departments.Single(d => d.Id == 121).Active = true;
        await RunAsync();

        Roles.Should().Equal(18);
        Jacket.SubjectToAcl.Should().BeTrue();
        _attributes[MarkerKey].Should().Be(Synced);
        (await RunAsync()).Should().Be(new ProductSyncResult(0, 0, 1));
    }

    [Test]
    public async Task A_product_keeps_to_the_departments_that_were_given()
    {
        _jacket.DepartmentIds = [20, 21, 30];

        await RunAsync();

        Roles.Should().Equal(17);
        Jacket.SubjectToAcl.Should().BeTrue();
        _attributes.Should().NotContainKey(MarkerKey);
        _warnings.Should().ContainSingle(line => line.Contains("2 of 3") && line.Contains("Grounds") && line.Contains("Council staff")
            && line.Contains("restricted to department(s) 120 "));
    }

    [Test]
    public async Task A_product_that_had_the_department_before_it_was_archived_keeps_it()
    {
        SyncedBefore().SubjectToAcl = true;
        _records.Add(new AclRecord { EntityId = 1052, EntityName = nameof(Product), CustomerRoleId = 18 });
        _jacket.DepartmentIds = [21];

        await RunAsync();

        Roles.Should().Equal(18);
        _attributes[MarkerKey].Should().Be(Synced);
        _warnings.Should().NotContain(line => line.Contains("Grounds"));
    }

    [Test]
    public async Task A_department_without_a_customer_role_does_not_open_the_product()
    {
        _departments.Single(d => d.Id == 120).CustomerRoleId = null;
        _jacket.DepartmentIds = [20];

        await RunAsync();

        Jacket.SubjectToAcl.Should().BeTrue();
        _attributes.Should().NotContainKey(MarkerKey);
        _warnings.Should().Contain(line => line.Contains("Staff") && line.Contains("no department (hidden)"));
    }

    [Test]
    public async Task A_department_nop_does_not_know_still_hides_the_product()
    {
        _jacket.DepartmentIds = [99];

        await RunAsync();

        Jacket.SubjectToAcl.Should().BeTrue();
        _attributes.Should().NotContainKey(MarkerKey);
    }

    [Test]
    public async Task A_role_an_admin_gave_is_kept_when_the_department_is_refused()
    {
        SyncedBefore().SubjectToAcl = true;
        _records.Add(new AclRecord { EntityId = 1052, EntityName = nameof(Product), CustomerRoleId = OtherRole });
        _jacket.DepartmentIds = [21];

        await RunAsync();

        Roles.Should().Equal(OtherRole);
        Jacket.SubjectToAcl.Should().BeTrue();
        _attributes[MarkerKey].Should().NotBe(Synced);
        _warnings.Should().ContainSingle(line => line.Contains("Grounds") && line.Contains("restricted to its other customer roles "));
    }

    [Test]
    public async Task A_product_moved_to_a_refused_department_leaves_the_old_one_and_is_hidden()
    {
        _jacket.DepartmentIds = [20];
        await RunAsync();
        Roles.Should().Equal(17);

        _jacket.DepartmentIds = [21];
        _jacket.WriteDate = "2026-12-01 08:00:00";
        await RunAsync();

        Roles.Should().BeEmpty();
        _savedSubjectToAcl.Should().BeTrue();
    }

    [Test]
    public async Task Two_departments_of_the_same_name_are_one_in_nop()
    {
        _odooDepartments.Add(new OdooDepartmentResponse { Id = 22, Name = "Staff", Active = true, Store = new Many2One { Id = 2, Name = "Summit" } });
        _jacket.DepartmentIds = [20, 22];

        await RunAsync();

        Roles.Should().Equal(17);
        _attributes[MarkerKey].Should().Be(Synced);
    }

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

    [Test]
    public async Task An_unknown_and_a_refused_department_are_both_counted()
    {
        _jacket.DepartmentIds = [99, 21];

        await RunAsync();

        _savedSubjectToAcl.Should().BeTrue();
        _warnings.Should().ContainSingle(line => line.Contains("2 of 2") && line.Contains("Grounds"));
    }

    [Test]
    public async Task A_product_left_open_by_a_failed_save_is_hidden_at_the_next_run()
    {
        SyncedBefore();
        _jacket.DepartmentIds = [21];
        _hidingFails = true;
        await RunAsync();
        _errors.Should().ContainSingle(line => line.Contains("department ACL"));
        _savedSubjectToAcl.Should().BeFalse();
        _attributes[MarkerKey].Should().NotBe(Synced);

        // As the next run reads it from the database
        _hidingFails = false;
        Jacket.SubjectToAcl = false;
        await RunAsync();

        _savedSubjectToAcl.Should().BeTrue();
    }

    [Test]
    public async Task A_product_shown_to_everyone_by_an_earlier_version_is_put_right_though_nothing_changed_in_odoo()
    {
        await RunAsync();
        Jacket.SubjectToAcl.Should().BeFalse();
        _attributes[MarkerKey].Should().Be(Synced);

        // As the earlier version left it: the department in Odoo, the marker saved, the product open
        _jacket.DepartmentIds = [20];
        (await RunAsync()).Updated.Should().Be(1);

        Roles.Should().Equal(17);
        Jacket.SubjectToAcl.Should().BeTrue();
        (await RunAsync()).Should().Be(new ProductSyncResult(0, 0, 1));
    }

    [Test]
    public async Task A_product_without_departments_in_odoo_stays_open_to_everyone()
    {
        await RunAsync();

        Jacket.SubjectToAcl.Should().BeFalse();
        _attributes[MarkerKey].Should().Be(Synced);
        _warnings.Should().NotContain(line => line.Contains("department"));
        (await RunAsync()).Should().Be(new ProductSyncResult(0, 0, 1));
    }

    [Test]
    public async Task A_product_whose_departments_are_all_given_is_synced()
    {
        _jacket.DepartmentIds = [20];

        await RunAsync();

        Roles.Should().Equal(17);
        _attributes[MarkerKey].Should().Be(Synced);
        _information.Should().ContainSingle(line => line.Contains("Department ACL applied") && line.Contains("120"));
        (await RunAsync()).Should().Be(new ProductSyncResult(0, 0, 1));
    }
}
