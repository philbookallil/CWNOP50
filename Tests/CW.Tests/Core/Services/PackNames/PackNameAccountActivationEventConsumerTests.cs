using AwesomeAssertions;
using Moq;
using Nop.Core;
using Nop.Core.Domain.Customers;
using Nop.Core.Events;
using Nop.Plugin.CW.Core.Domain.Customers;
using Nop.Plugin.CW.Core.Domain.PackNames;
using Nop.Plugin.CW.Core.Services.PackNames;
using Nop.Services.Common;
using Nop.Services.Customers;
using Nop.Services.Localization;
using Nop.Services.Logging;
using NUnit.Framework;

namespace CW.Tests.Core.Services.PackNames;

/// <summary>
/// A packname created while its customer's account was not active (a registration waiting for an administrator or for
/// the e-mail link) is switched on the first time the account is seen active. The wait ends then, or earlier when anyone
/// switches the packname on, so a packname switched off afterwards stays off; a save that fails keeps the wait for the
/// next update of the customer.
/// </summary>
[TestFixture]
public class PackNameAccountActivationEventConsumerTests
{
    private static readonly string _key = ExtendedCustomerAttributeNames.PackNameAwaitsAccount;

    private Mock<IGenericAttributeService> _attributes;
    private Mock<IPackNameService> _packNames;
    private Mock<ICustomerActivityService> _activity;
    private Mock<ICustomerService> _customers;
    private PackNameAccountActivationEventConsumer _consumer;
    private Customer _customer;
    private PackName _packName;

    //the customer's stored attribute: the id of the packname that waits, or null
    private int? _waiting;

    private Task CustomerUpdatedAsync() => _consumer.HandleEventAsync(new EntityUpdatedEvent<Customer>(_customer));

    private Task PackNameUpdatedAsync() => _consumer.HandleEventAsync(new EntityUpdatedEvent<PackName>(_packName));

    [SetUp]
    public void SetUp()
    {
        _customer = new Customer { Id = 1051, Active = true };
        _packName = new PackName { Id = 401, Name = "Cy Hart", CustomerId = 1051, Active = false };
        _waiting = 401;

        _attributes = new Mock<IGenericAttributeService>();
        _attributes.Setup(service => service.GetAttributeAsync(_customer, _key, 0, 0)).ReturnsAsync(() => _waiting ?? 0);
        _attributes.Setup(service => service.GetAttributeAsync<Customer, int>(1051, _key, 0, 0)).ReturnsAsync(() => _waiting ?? 0);
        _attributes.Setup(service => service.SaveAttributeAsync<int?>(It.Is<BaseEntity>(entity => entity.Id == 1051), _key, null, 0))
            .Callback(() => _waiting = null).Returns(Task.CompletedTask);

        _customers = new Mock<ICustomerService>();
        _customers.Setup(service => service.GetCustomerByIdAsync(1051)).ReturnsAsync(_customer);

        var localization = new Mock<ILocalizationService>();
        localization.Setup(service => service.GetResourceAsync(It.IsAny<string>())).ReturnsAsync("edited {0}");

        _activity = new Mock<ICustomerActivityService>();
        _packNames = new Mock<IPackNameService>();
        _packNames.Setup(service => service.GetPackNameByIdAsync(401)).ReturnsAsync(_packName);

        _consumer = new PackNameAccountActivationEventConsumer(_activity.Object, _customers.Object, _attributes.Object,
            localization.Object, _packNames.Object);

        //a saved packname publishes its own update, as the repository does
        _packNames.Setup(service => service.UpdatePackNameAsync(It.IsAny<PackName>()))
            .Returns<PackName>(packName => _consumer.HandleEventAsync(new EntityUpdatedEvent<PackName>(packName)));
    }

    #region The account becomes active

    [Test]
    public async Task The_waiting_packname_is_switched_on_when_the_account_becomes_active_and_the_wait_ends()
    {
        await CustomerUpdatedAsync();

        _packName.Active.Should().BeTrue();
        _packNames.Verify(service => service.UpdatePackNameAsync(_packName), Times.Once);
        _waiting.Should().BeNull();
        _activity.Verify(service => service.InsertActivityAsync(_customer, "EditPackName", "edited Cy Hart", _packName), Times.Once);
    }

    [Test]
    public async Task An_account_still_waiting_leaves_its_packname_off_and_reads_nothing()
    {
        _customer.Active = false;

        await CustomerUpdatedAsync();

        _packName.Active.Should().BeFalse();
        _waiting.Should().Be(401);
        _attributes.VerifyNoOtherCalls();
        _packNames.VerifyNoOtherCalls();
    }

    [Test]
    public async Task A_deleted_customer_switches_nothing_on()
    {
        _customer.Deleted = true;

        await CustomerUpdatedAsync();

        _packName.Active.Should().BeFalse();
        _packNames.VerifyNoOtherCalls();
    }

    [Test]
    public async Task An_active_customer_with_nothing_waiting_touches_no_packname()
    {
        _waiting = null;

        await CustomerUpdatedAsync();

        _packNames.VerifyNoOtherCalls();
        _attributes.Verify(service => service.SaveAttributeAsync(It.IsAny<BaseEntity>(), It.IsAny<string>(), It.IsAny<int?>(), It.IsAny<int>()), Times.Never);
    }

    [Test]
    public async Task A_save_that_fails_keeps_the_wait_so_the_next_update_tries_again()
    {
        _packNames.Setup(service => service.UpdatePackNameAsync(It.IsAny<PackName>())).ThrowsAsync(new TimeoutException());

        var act = CustomerUpdatedAsync;

        await act.Should().ThrowAsync<TimeoutException>();
        _waiting.Should().Be(401);
    }

    [TestCase(true, 1051)]
    [TestCase(false, 2000)]
    [TestCase(false, null)]
    public async Task A_deleted_packname_or_one_no_longer_the_customers_stays_off_and_the_wait_ends(bool deleted, int? customerId)
    {
        _packName.Deleted = deleted;
        _packName.CustomerId = customerId;

        await CustomerUpdatedAsync();

        _packName.Active.Should().BeFalse();
        _packNames.Verify(service => service.UpdatePackNameAsync(It.IsAny<PackName>()), Times.Never);
        _waiting.Should().BeNull();
    }

    [Test]
    public async Task A_packname_that_no_longer_exists_only_ends_the_wait()
    {
        _waiting = 999;

        await CustomerUpdatedAsync();

        _packNames.Verify(service => service.UpdatePackNameAsync(It.IsAny<PackName>()), Times.Never);
        _waiting.Should().BeNull();
    }

    #endregion

    #region The packname is switched on or off by someone

    [Test]
    public async Task A_packname_switched_off_after_the_account_became_active_stays_off()
    {
        await CustomerUpdatedAsync();

        _packName.Active = false;
        await PackNameUpdatedAsync();
        await CustomerUpdatedAsync();

        _packName.Active.Should().BeFalse();
        _packNames.Verify(service => service.UpdatePackNameAsync(It.IsAny<PackName>()), Times.Once);
    }

    [Test]
    public async Task A_waiting_packname_switched_on_and_off_again_by_a_manager_stays_off_when_the_account_becomes_active()
    {
        _customer.Active = false;

        _packName.Active = true;
        await PackNameUpdatedAsync();
        _packName.Active = false;
        await PackNameUpdatedAsync();

        _waiting.Should().BeNull();

        _customer.Active = true;
        await CustomerUpdatedAsync();

        _packName.Active.Should().BeFalse();
        _packNames.Verify(service => service.UpdatePackNameAsync(It.IsAny<PackName>()), Times.Never);
    }

    [Test]
    public async Task A_packname_saved_switched_off_reads_nothing()
    {
        await PackNameUpdatedAsync();

        _waiting.Should().Be(401);
        _attributes.VerifyNoOtherCalls();
    }

    [Test]
    public async Task Switching_on_another_packname_of_the_customer_keeps_the_wait()
    {
        _waiting = 402;
        _packName.Active = true;

        await PackNameUpdatedAsync();

        _waiting.Should().Be(402);
    }

    [Test]
    public async Task A_packname_without_a_customer_reads_nothing()
    {
        _packName.Active = true;
        _packName.CustomerId = null;

        await PackNameUpdatedAsync();

        _attributes.VerifyNoOtherCalls();
    }

    #endregion
}
