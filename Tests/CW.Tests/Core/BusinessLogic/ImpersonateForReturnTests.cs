using System.Linq.Expressions;
using AwesomeAssertions;
using Moq;
using Nop.Core;
using Nop.Core.Caching;
using Nop.Core.Domain;
using Nop.Core.Domain.Customers;
using Nop.Core.Domain.Orders;
using Nop.Core.Domain.Stores;
using Nop.Data;
using Nop.Plugin.CW.Core.BusinessLogic;
using Nop.Plugin.CW.Core.Domain.Exchanges;
using Nop.Services.Authentication;
using Nop.Services.Common;
using Nop.Services.Configuration;
using Nop.Services.Customers;
using Nop.Services.Localization;
using Nop.Services.Logging;
using Nop.Services.Security;
using Nop.Services.Stores;
using NUnit.Framework;

namespace CW.Tests.Core.BusinessLogic;

/// <summary>
/// Acting as the customer of a return: at once on this store, through a link on another one. A link works once, for a few
/// minutes, only on its own store and only for somebody who may act as the customer; finishing goes back to the return
/// </summary>
[TestFixture]
public class ImpersonateForReturnTests
{
    private const string LinkNotValid = "Plugins.CW.Core.Impersonation.LinkNotValid";

    private readonly Store _origin = new() { Id = 1, Url = "https://one.example.com/" };
    private readonly Store _other = new() { Id = 2, Url = "https://two.example.com" };

    private List<ImpersonationToken> _records = null!;
    private Customer _owner = null!;
    private Customer _customer = null!;
    private Store _currentStore = null!;
    private Customer? _actingFor;
    private HashSet<int> _closedStores = null!;
    private HashSet<int> _mayEnterClosedStores = null!;
    private HashSet<int> _administrators = null!;
    private bool _permitted;
    private bool _spentByAnother;
    private Mock<IAuthenticationService> _authenticationService = null!;
    private Mock<ICustomerActivityService> _activityService = null!;
    private Mock<IGenericAttributeService> _attributeService = null!;
    private CustomersLogic _logic = null!;

    [SetUp]
    public void SetUp()
    {
        _records = [];
        _owner = new Customer { Id = 10, Email = "staff@example.com", Active = true };
        _customer = new Customer { Id = 20, Email = "customer@example.com", Active = true, RequireReLogin = true };
        _currentStore = _origin;
        _actingFor = null;
        _closedStores = [];
        _mayEnterClosedStores = [];
        _administrators = [10];
        _permitted = true;
        _spentByAnother = false;

        var repository = new Mock<IRepository<ImpersonationToken>>();
        repository.Setup(repo => repo.GetAllAsync(It.IsAny<Func<IQueryable<ImpersonationToken>, IQueryable<ImpersonationToken>>>(),
                It.IsAny<Func<ICacheKeyService, CacheKey>>(), It.IsAny<bool>()))
            .ReturnsAsync((Func<IQueryable<ImpersonationToken>, IQueryable<ImpersonationToken>> filter, Func<ICacheKeyService, CacheKey> _, bool _) =>
                filter(_records.AsQueryable()).ToList());
        repository.Setup(repo => repo.InsertAsync(It.IsAny<ImpersonationToken>(), It.IsAny<bool>()))
            .Callback((ImpersonationToken record, bool _) => { record.Id = _records.Count + 1; _records.Add(record); });
        repository.Setup(repo => repo.DeleteAsync(It.IsAny<ImpersonationToken>(), It.IsAny<bool>()))
            .Callback((ImpersonationToken record, bool _) => _records.Remove(record));
        repository.Setup(repo => repo.DeleteAsync(It.IsAny<Expression<Func<ImpersonationToken, bool>>>()))
            .ReturnsAsync((Expression<Func<ImpersonationToken, bool>> predicate) => _spentByAnother ? 0 : _records.RemoveAll(new Predicate<ImpersonationToken>(predicate.Compile())));

        var customerService = new Mock<ICustomerService>();
        customerService.Setup(service => service.GetCustomerByIdAsync(10)).ReturnsAsync(() => _owner);
        customerService.Setup(service => service.GetCustomerByIdAsync(20)).ReturnsAsync(() => _customer);
        customerService.Setup(service => service.IsAdminAsync(It.IsAny<Customer>(), It.IsAny<bool>()))
            .ReturnsAsync((Customer customer, bool _) => _administrators.Contains(customer.Id));

        var permissionService = new Mock<IPermissionService>();
        permissionService.Setup(service => service.AuthorizeAsync(StandardPermission.Customers.CUSTOMERS_IMPERSONATION, It.Is<Customer>(customer => customer.Id == 10)))
            .ReturnsAsync(() => _permitted);
        permissionService.Setup(service => service.AuthorizeAsync(StandardPermission.PublicStore.ACCESS_CLOSED_STORE, It.IsAny<Customer>()))
            .ReturnsAsync((string _, Customer customer) => _mayEnterClosedStores.Contains(customer.Id));

        var settingService = new Mock<ISettingService>();
        settingService.Setup(service => service.LoadSettingAsync<StoreInformationSettings>(It.IsAny<int>()))
            .ReturnsAsync((int storeId) => new StoreInformationSettings { StoreClosed = _closedStores.Contains(storeId) });

        var localizationService = new Mock<ILocalizationService>();
        localizationService.Setup(service => service.GetResourceAsync(It.IsAny<string>())).ReturnsAsync((string key) => key);

        var storeContext = new Mock<IStoreContext>();
        storeContext.Setup(context => context.GetCurrentStoreAsync()).ReturnsAsync(() => _currentStore);

        var storeService = new Mock<IStoreService>();
        storeService.Setup(service => service.GetStoreByIdAsync(1)).ReturnsAsync(_origin);
        storeService.Setup(service => service.GetStoreByIdAsync(2)).ReturnsAsync(_other);

        var workContext = new Mock<IWorkContext>();
        workContext.Setup(context => context.GetCurrentCustomerAsync()).ReturnsAsync(() => _owner);
        workContext.SetupGet(context => context.OriginalCustomerIfImpersonated).Returns(() => _actingFor!);

        _authenticationService = new Mock<IAuthenticationService>();
        _activityService = new Mock<ICustomerActivityService>();
        _attributeService = new Mock<IGenericAttributeService>();

        _logic = new CustomersLogic(_authenticationService.Object, _activityService.Object, customerService.Object, _attributeService.Object,
            localizationService.Object, permissionService.Object, repository.Object, settingService.Object, storeContext.Object, storeService.Object, workContext.Object);
    }

    private Task<string> AskAsync(int storeId) =>
        _logic.ImpersonateForReturnAsync(new ReturnRequest { Id = 7, StoreId = storeId, CustomerId = 20 });

    /// <summary>
    /// Asks for a link on the first store and opens the browser on the second
    /// </summary>
    private async Task<string> AskAndArriveAsync()
    {
        var link = await AskAsync(2);
        _currentStore = _other;

        return link[(link.LastIndexOf('/') + 1)..];
    }

    private void SessionStarted(Times times) =>
        _attributeService.Verify(service => service.SaveAttributeAsync<int?>(_owner, NopCustomerDefaults.ImpersonatedCustomerIdAttribute, 20, 0), times);

    private void SignedInByLink(Times times) =>
        _authenticationService.Verify(service => service.SignInAsync(_owner, false), times);

    private static async Task RefusedAsync(Func<Task> action, string message) =>
        (await action.Should().ThrowAsync<NopException>()).WithMessage(message);

    [Test]
    public async Task On_this_store_the_session_starts_at_once()
    {
        (await AskAsync(1)).Should().BeNull();

        SessionStarted(Times.Once());
        _customer.RequireReLogin.Should().BeFalse();
        _records.Should().BeEmpty();
    }

    [Test]
    public async Task On_another_store_the_answer_is_a_link_and_no_session_starts_yet()
    {
        var link = await AskAsync(2);

        link.Should().MatchRegex("^https://two\\.example\\.com/impersonation/[A-Za-z0-9_-]{40,}$");
        SessionStarted(Times.Never());

        var record = _records.Should().ContainSingle().Subject;
        link.Should().NotContain(record.TokenHash, "only the hash is kept");
        record.Should().BeEquivalentTo(new { OwnerId = 10, CustomerId = 20, StoreId = 2, OriginStoreId = 1, ReturnRequestId = 7, UsedOnUtc = (DateTime?)null });
    }

    [Test]
    public async Task A_new_link_replaces_the_earlier_ones_of_the_same_person_only()
    {
        _records.Add(new ImpersonationToken { Id = 90, OwnerId = 10, TokenHash = "old" });
        _records.Add(new ImpersonationToken { Id = 91, OwnerId = 11, TokenHash = "somebody else" });

        await AskAsync(2);

        _records.Should().HaveCount(2).And.NotContain(record => record.TokenHash == "old");
    }

    [TestCase(1)]
    [TestCase(2)]
    public async Task Without_the_impersonation_permission_it_is_refused(int storeId)
    {
        _permitted = false;

        await RefusedAsync(() => AskAsync(storeId), "Admin.AccessDenied.Description");
        SessionStarted(Times.Never());
        _records.Should().BeEmpty();
    }

    [TestCase(1)]
    [TestCase(2)]
    public async Task A_customer_who_is_not_active_is_refused(int storeId)
    {
        _customer.Active = false;

        await RefusedAsync(() => AskAsync(storeId), "Admin.Customers.Customers.Impersonate.Inactive");
    }

    [TestCase(1)]
    [TestCase(2)]
    public async Task A_store_closed_to_the_customer_is_refused(int storeId)
    {
        _closedStores = [storeId];

        await RefusedAsync(() => AskAsync(storeId), "Plugins.CW.Core.Admin.Returns.Impersonate.StoreClosed");
        SessionStarted(Times.Never());
        _records.Should().BeEmpty();

        _mayEnterClosedStores = [20];
        await AskAsync(storeId);
    }

    [Test]
    public async Task A_store_that_closes_before_the_link_is_used_is_refused()
    {
        var token = await AskAndArriveAsync();
        _closedStores = [2];

        await RefusedAsync(() => _logic.ImpersonateByTokenAsync(token), "Plugins.CW.Core.Admin.Returns.Impersonate.StoreClosed");
        SignedInByLink(Times.Never());
    }

    [TestCase(1)]
    [TestCase(2)]
    public async Task Somebody_already_acting_as_somebody_else_is_refused(int storeId)
    {
        _actingFor = new Customer { Id = 40 };

        await RefusedAsync(() => AskAsync(storeId), "Plugins.CW.Core.Admin.Returns.Impersonate.SessionOpen");
        SessionStarted(Times.Never());
        _records.Should().BeEmpty();
    }

    [TestCase(true)]
    [TestCase(false)]
    public async Task A_customer_who_no_longer_exists_is_refused(bool deleted)
    {
        if (deleted)
            _customer.Deleted = true;
        else
            _customer = null!;

        await RefusedAsync(() => AskAsync(2), "Plugins.CW.Core.Admin.Returns.Impersonate.CustomerNotFound");
    }

    [Test]
    public async Task Only_an_administrator_acts_as_an_administrator()
    {
        _administrators = [20];

        await RefusedAsync(() => AskAsync(1), "Admin.Customers.Customers.NonAdminNotImpersonateAsAdminError");
    }

    [Test]
    public async Task A_store_that_no_longer_exists_is_refused()
        => await RefusedAsync(() => AskAsync(3), "Plugins.CW.Core.Admin.Returns.Impersonate.StoreNotFound");

    [Test]
    public async Task The_link_signs_the_staff_member_in_and_starts_the_session()
    {
        await _logic.ImpersonateByTokenAsync(await AskAndArriveAsync());

        SignedInByLink(Times.Once());
        SessionStarted(Times.Once());
        _records.Single().UsedOnUtc.Should().NotBeNull();

        //nobody is signed in on the store yet, so the log names the member of staff itself
        _activityService.Verify(service => service.InsertActivityAsync(_owner, "Impersonation.Started", It.IsAny<string>(), _customer), Times.Once);
        _activityService.Verify(service => service.InsertActivityAsync(_customer, "Impersonation.Started", It.IsAny<string>(), _owner), Times.Once);
    }

    [Test]
    public async Task Of_two_requests_at_once_only_one_starts_a_session()
    {
        var token = await AskAndArriveAsync();
        _spentByAnother = true;

        await RefusedAsync(() => _logic.ImpersonateByTokenAsync(token), LinkNotValid);
        SignedInByLink(Times.Never());
        SessionStarted(Times.Never());
    }

    [Test]
    public async Task A_link_works_once()
    {
        var token = await AskAndArriveAsync();
        await _logic.ImpersonateByTokenAsync(token);

        await RefusedAsync(() => _logic.ImpersonateByTokenAsync(token), LinkNotValid);
        SessionStarted(Times.Once());
    }

    [TestCase(4, true)]
    [TestCase(6, false)]
    public async Task A_link_works_for_five_minutes(int minutes, bool works)
    {
        var token = await AskAndArriveAsync();
        _records.Single().CreatedOnUtc = DateTime.UtcNow.AddMinutes(-minutes);

        if (works)
            await _logic.ImpersonateByTokenAsync(token);
        else
            await RefusedAsync(() => _logic.ImpersonateByTokenAsync(token), LinkNotValid);

        SessionStarted(works ? Times.Once() : Times.Never());
    }

    [Test]
    public async Task A_link_works_only_on_its_own_store()
    {
        var token = await AskAndArriveAsync();
        _currentStore = _origin;

        await RefusedAsync(() => _logic.ImpersonateByTokenAsync(token), LinkNotValid);
        SignedInByLink(Times.Never());
    }

    [TestCase(null)]
    [TestCase("")]
    [TestCase("made-up")]
    public async Task A_token_nobody_was_given_is_refused(string? token)
    {
        await AskAndArriveAsync();

        await RefusedAsync(() => _logic.ImpersonateByTokenAsync(token!), LinkNotValid);
        SignedInByLink(Times.Never());
    }

    [TestCase("inactive")]
    [TestCase("deleted")]
    [TestCase("must sign in again")]
    public async Task A_link_of_somebody_who_can_no_longer_sign_in_is_refused(string state)
    {
        var token = await AskAndArriveAsync();
        _owner.Active = state != "inactive";
        _owner.Deleted = state == "deleted";
        _owner.RequireReLogin = state == "must sign in again";

        await RefusedAsync(() => _logic.ImpersonateByTokenAsync(token), LinkNotValid);
        SignedInByLink(Times.Never());
    }

    [Test]
    public async Task The_permission_is_checked_again_when_the_link_is_used_and_the_link_is_spent()
    {
        var token = await AskAndArriveAsync();
        _permitted = false;

        await RefusedAsync(() => _logic.ImpersonateByTokenAsync(token), "Admin.AccessDenied.Description");
        SignedInByLink(Times.Never());
        _records.Should().BeEmpty("a session that never started has no way back");

        _permitted = true;
        await RefusedAsync(() => _logic.ImpersonateByTokenAsync(token), LinkNotValid);
    }

    [Test]
    public async Task Finishing_signs_out_of_the_other_store_and_goes_back_to_the_return()
    {
        await _logic.ImpersonateByTokenAsync(await AskAndArriveAsync());

        (await _logic.FinishImpersonationAsync(_owner, _customer)).Should().Be("https://one.example.com/Admin/ReturnRequest/Edit/7");

        _authenticationService.Verify(service => service.SignOutAsync(), Times.Once);
        _records.Should().BeEmpty();
    }

    [Test]
    public async Task Finishing_on_the_first_store_keeps_the_sign_in_there()
    {
        await _logic.ImpersonateByTokenAsync(await AskAndArriveAsync());
        _currentStore = _origin;

        (await _logic.FinishImpersonationAsync(_owner, _customer)).Should().NotBeNull();

        _authenticationService.Verify(service => service.SignOutAsync(), Times.Never);
        _records.Should().BeEmpty();
    }

    [Test]
    public async Task A_link_whose_session_was_never_finished_does_not_catch_a_later_one()
    {
        await _logic.ImpersonateByTokenAsync(await AskAndArriveAsync());
        _records.Single().UsedOnUtc = DateTime.UtcNow.AddHours(-25);

        //nop's own button leaves the record; the age rules it out
        (await _logic.FinishImpersonationAsync(_owner, _customer)).Should().BeNull();
        _authenticationService.Verify(service => service.SignOutAsync(), Times.Never);

        //the button of a return of this store deletes it
        _currentStore = _origin;
        await AskAsync(1);
        _records.Should().BeEmpty();
    }

    [Test]
    public async Task A_session_no_link_opened_is_left_to_nop()
    {
        await AskAsync(1);
        (await _logic.FinishImpersonationAsync(_owner, _customer)).Should().BeNull();

        //a link that was never followed opened nothing either
        await AskAsync(2);
        (await _logic.FinishImpersonationAsync(_owner, _customer)).Should().BeNull();
        _records.Should().ContainSingle();
    }
}
