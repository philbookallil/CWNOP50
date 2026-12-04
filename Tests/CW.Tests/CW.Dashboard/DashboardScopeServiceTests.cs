using AwesomeAssertions;
using Moq;
using Nop.Core;
using Nop.Core.Domain.Customers;
using Nop.Core.Domain.Stores;
using Nop.Plugin.CW.Core.Domain.PackNames;
using Nop.Plugin.CW.Core.Services.MultiStores;
using Nop.Plugin.CW.Core.Services.PackNames;
using Nop.Plugin.CW.Dashboard.Services;
using Nop.Plugin.CW.Dashboard.Services.Security;
using Nop.Services.Security;
using Nop.Services.Stores;
using NUnit.Framework;

namespace CW.Tests.CW.Dashboard;

/// <summary>
/// A user allowed every store picks one; a manager sees only the store of their own packname's list, whatever the
/// request asks for; anyone else sees none.
/// </summary>
[TestFixture]
public class DashboardScopeServiceTests
{
    #region Utilities

    private const int CustomerId = 63;
    private const int PackNameId = 4;

    private Mock<IPermissionService> _permissions = null!;
    private Mock<IPackNameService> _packNames = null!;
    private Mock<IMultiStoreService> _multiStores = null!;
    private Mock<IStoreService> _stores = null!;
    private Mock<IStoreContext> _storeContext = null!;

    [SetUp]
    public void SetUp()
    {
        _permissions = new Mock<IPermissionService>();
        _permissions.Setup(p => p.AuthorizeAsync(It.IsAny<string>())).ReturnsAsync(false);

        _packNames = new Mock<IPackNameService>();
        _multiStores = new Mock<IMultiStoreService>();

        _stores = new Mock<IStoreService>();
        _stores.Setup(s => s.GetStoreByIdAsync(It.IsAny<int>())).ReturnsAsync((Store)null!);
        _stores.Setup(s => s.GetStoreByIdAsync(2)).ReturnsAsync(new Store { Id = 2 });

        _storeContext = new Mock<IStoreContext>();
        _storeContext.Setup(s => s.GetCurrentStoreAsync()).ReturnsAsync(new Store { Id = 1 });
    }

    private DashboardScopeService Service()
    {
        var workContext = new Mock<IWorkContext>();
        workContext.Setup(w => w.GetCurrentCustomerAsync()).ReturnsAsync(new Customer { Id = CustomerId });

        return new DashboardScopeService(_multiStores.Object, _packNames.Object, _permissions.Object,
            _storeContext.Object, _stores.Object, workContext.Object);
    }

    private void Grant(string permission) =>
        _permissions.Setup(p => p.AuthorizeAsync(permission)).ReturnsAsync(true);

    private void OwnPackName(bool manager, int? storeId)
    {
        _packNames.Setup(p => p.GetPackNameByCustomerIdAsync(CustomerId))
            .ReturnsAsync(new PackName { Id = PackNameId, CustomerId = CustomerId, Manager = manager });
        _multiStores.Setup(m => m.GetManagerStoreIdAsync(PackNameId)).ReturnsAsync(storeId);
    }

    #endregion

    #region All stores

    [Test]
    public async Task All_stores_user_gets_the_requested_store_and_the_picker()
    {
        Grant(DashboardPermissionConfigManager.VIEW_ALL_STORES);

        (await Service().GetScopeAsync(2)).Should().Be(new DashboardScope(2, true));
    }

    [TestCase(0)]
    [TestCase(99)]
    public async Task All_stores_user_without_a_valid_request_gets_the_current_store(int requested)
    {
        Grant(DashboardPermissionConfigManager.VIEW_ALL_STORES);

        (await Service().GetScopeAsync(requested)).Should().Be(new DashboardScope(1, true));
    }

    [Test]
    public async Task All_stores_wins_over_own_store()
    {
        Grant(DashboardPermissionConfigManager.VIEW_ALL_STORES);
        Grant(DashboardPermissionConfigManager.VIEW_OWN_STORE);
        OwnPackName(manager: true, storeId: 5);

        (await Service().GetScopeAsync(2)).Should().Be(new DashboardScope(2, true));
    }

    #endregion

    #region Own store

    [TestCase(0)]
    [TestCase(1)]
    [TestCase(2)]
    public async Task Manager_gets_their_own_store_whatever_is_requested(int requested)
    {
        Grant(DashboardPermissionConfigManager.VIEW_OWN_STORE);
        OwnPackName(manager: true, storeId: 2);

        (await Service().GetScopeAsync(requested)).Should().Be(new DashboardScope(2, false));
    }

    [Test]
    public async Task Own_store_user_whose_packname_is_not_a_manager_gets_none()
    {
        Grant(DashboardPermissionConfigManager.VIEW_OWN_STORE);
        OwnPackName(manager: false, storeId: 2);

        (await Service().GetScopeAsync(2)).Should().Be(DashboardScope.None);
    }

    [Test]
    public async Task Own_store_user_without_a_packname_gets_none()
    {
        Grant(DashboardPermissionConfigManager.VIEW_OWN_STORE);

        (await Service().GetScopeAsync(2)).Should().Be(DashboardScope.None);
    }

    [Test]
    public async Task Manager_whose_list_has_no_store_gets_none()
    {
        Grant(DashboardPermissionConfigManager.VIEW_OWN_STORE);
        OwnPackName(manager: true, storeId: null);

        (await Service().GetScopeAsync(2)).Should().Be(DashboardScope.None);
    }

    #endregion

    [Test]
    public async Task User_without_either_permission_gets_none()
    {
        OwnPackName(manager: true, storeId: 2);

        (await Service().GetScopeAsync(2)).Should().Be(DashboardScope.None);
    }
}
