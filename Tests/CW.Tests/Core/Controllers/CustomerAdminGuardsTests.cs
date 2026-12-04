using AwesomeAssertions;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Moq;
using Nop.Core;
using Nop.Core.Domain.Customers;
using Nop.Core.Events;
using Nop.Plugin.CW.Core.Areas.Admin.Controllers;
using Nop.Plugin.CW.Core.Areas.Admin.Models.Customers;
using Nop.Plugin.CW.Core.Services.Customers;
using Nop.Services.Common;
using Nop.Services.Localization;
using Nop.Services.Messages;
using NUnit.Framework;

namespace CW.Tests.Core.Controllers;

/// <summary>
/// CW's customer admin page keeps nop's rule that only an administrator changes an administrator's data: a save of
/// the edit form and the removal of the multi-factor provider are refused when the customer is an administrator and
/// the person signed in is not
/// </summary>
[TestFixture]
public class CustomerAdminGuardsTests
{
    private readonly Customer _administrator = new() { Id = 5 };
    private readonly Customer _registered = new() { Id = 6 };
    private readonly Customer _storeManager = new() { Id = 7 };
    private readonly Customer _otherAdministrator = new() { Id = 8 };

    private Mock<ICustomerOverrideService> _customerService = null!;
    private Mock<IWorkContext> _workContext = null!;
    private Mock<INotificationService> _notificationService = null!;
    private Mock<IGenericAttributeService> _genericAttributeService = null!;

    [SetUp]
    public void SetUp()
    {
        _customerService = new Mock<ICustomerOverrideService>();
        foreach (var customer in new[] { _administrator, _registered, _storeManager, _otherAdministrator })
            _customerService.Setup(service => service.GetCustomerByIdAsync(customer.Id)).ReturnsAsync(customer);
        _customerService.Setup(service => service.IsAdminAsync(It.IsAny<Customer>(), It.IsAny<bool>()))
            .ReturnsAsync((Customer customer, bool _) => customer == _administrator || customer == _otherAdministrator);

        _workContext = new Mock<IWorkContext>();
        _notificationService = new Mock<INotificationService>();
        _genericAttributeService = new Mock<IGenericAttributeService>();
    }

    private ExtendedCustomerController CustomerPage(Customer signedIn)
    {
        _workContext.Setup(context => context.GetCurrentCustomerAsync()).ReturnsAsync(signedIn);

        var localizationService = new Mock<ILocalizationService>();
        localizationService.Setup(service => service.GetResourceAsync(It.IsAny<string>())).ReturnsAsync((string key) => key);

        var controller = TestObject.Create<ExtendedCustomerController>();
        TestObject.Set(controller, "_customerService", _customerService.Object);
        TestObject.Set(controller, "_workContext", _workContext.Object);
        TestObject.Set(controller, "_notificationService", _notificationService.Object);
        TestObject.Set(controller, "_genericAttributeService", _genericAttributeService.Object);
        TestObject.Set(controller, "_eventPublisher", new Mock<IEventPublisher>().Object);
        TestObject.Set(controller, "_localizationService", localizationService.Object);
        return controller;
    }

    private static void ShouldGoBackToTheEditPage(IActionResult result, int customerId)
    {
        var redirect = result.Should().BeOfType<RedirectToActionResult>().Subject;
        redirect.ActionName.Should().Be("Edit");
        redirect.RouteValues.Should().ContainKey("id").WhoseValue.Should().Be(customerId);
    }

    [Test]
    public async Task ANonAdministratorCannotSaveAnAdministrator()
    {
        var result = await CustomerPage(_storeManager)
            .Edit(new ExtendedCustomerModel { Id = _administrator.Id }, false, new FormCollection([]));

        ShouldGoBackToTheEditPage(result, _administrator.Id);
        _notificationService.Verify(service => service.ErrorNotification(It.IsAny<string>(), It.IsAny<bool>()), Times.Once);
        _customerService.Verify(service => service.GetAllCustomerRolesAsync(It.IsAny<bool>()), Times.Never);
        _customerService.Verify(service => service.UpdateCustomerAsync(It.IsAny<Customer>()), Times.Never);
    }

    [Test]
    public async Task ANonAdministratorCannotRemoveAnAdministratorsMultiFactorProvider()
    {
        var result = await CustomerPage(_storeManager).RemoveBindMFA(_administrator.Id);

        ShouldGoBackToTheEditPage(result, _administrator.Id);
        _notificationService.Verify(service => service.ErrorNotification(It.IsAny<string>(), It.IsAny<bool>()), Times.Once);
        _genericAttributeService.Verify(service => service.SaveAttributeAsync(It.IsAny<Customer>(),
            NopCustomerDefaults.SelectedMultiFactorAuthenticationProviderAttribute, It.IsAny<string>(), It.IsAny<int>()), Times.Never);
    }

    [Test]
    public async Task AnAdministratorRemovesAnotherAdministratorsMultiFactorProvider()
    {
        var result = await CustomerPage(_otherAdministrator).RemoveBindMFA(_administrator.Id);

        ShouldGoBackToTheEditPage(result, _administrator.Id);
        _genericAttributeService.Verify(service => service.SaveAttributeAsync(_administrator,
            NopCustomerDefaults.SelectedMultiFactorAuthenticationProviderAttribute, string.Empty, It.IsAny<int>()), Times.Once);
    }

    [Test]
    public async Task ANonAdministratorRemovesARegisteredCustomersMultiFactorProvider()
    {
        var result = await CustomerPage(_storeManager).RemoveBindMFA(_registered.Id);

        ShouldGoBackToTheEditPage(result, _registered.Id);
        _genericAttributeService.Verify(service => service.SaveAttributeAsync(_registered,
            NopCustomerDefaults.SelectedMultiFactorAuthenticationProviderAttribute, string.Empty, It.IsAny<int>()), Times.Once);
    }
}
