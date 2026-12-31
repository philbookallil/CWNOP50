using AwesomeAssertions;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.AspNetCore.Mvc.ViewComponents;
using Microsoft.AspNetCore.Mvc.ViewFeatures;
using Moq;
using Nop.Core;
using Nop.Core.Domain.Customers;
using Nop.Core.Domain.Directory;
using Nop.Core.Domain.Stores;
using Nop.Core.Events;
using Nop.Core.Infrastructure;
using Nop.Plugin.CW.Core.Components;
using Nop.Plugin.CW.Core.Constants;
using Nop.Plugin.CW.Core.Factories;
using Nop.Plugin.CW.Core.Models.Exchanges;
using Nop.Plugin.CW.Core.Services.Exchanges;
using Nop.Plugin.CW.Core.Services.Settings;
using Nop.Services.Catalog;
using Nop.Services.Directory;
using Nop.Services.Orders;
using NUnit.Framework;

namespace CW.Tests.Core.Components;

/// <summary>
/// The exchange fees of the cart: shown whenever the cart charges them, whatever the Exchanges switch says
/// </summary>
[TestFixture]
[NonParallelizable]
public class ExchangesCartFeesTests
{
    private IEngine _engine = null!;

    [SetUp]
    public void SetUp()
    {
        _engine = EngineContext.Current;
        var engine = new Mock<IEngine>();
        engine.Setup(mock => mock.Resolve<IEventPublisher>(null)).Returns(Mock.Of<IEventPublisher>());
        EngineContext.Replace(engine.Object);
    }

    [TearDown]
    public void TearDown() => EngineContext.Replace(_engine);

    [Test]
    public async Task The_cart_shows_the_fees_it_charges()
    {
        var customer = new Customer { Id = 4 };
        var store = new Store { Id = 1 };
        var fees = new ExchangesFeesModel();
        fees.Fees.Add(new() { FeeAmount = 12m });

        var workContext = new Mock<IWorkContext>();
        workContext.Setup(context => context.GetCurrentCustomerAsync()).ReturnsAsync(customer);
        var storeContext = new Mock<IStoreContext>();
        storeContext.Setup(context => context.GetCurrentStoreAsync()).ReturnsAsync(store);
        var factory = new Mock<IExchangesModelFactory>();
        factory.Setup(mock => mock.PrepareExchangesFeesModelFromCartAsync(customer, store)).ReturnsAsync(fees);
        var display = new Mock<IExchangesDisplayService>();
        display.Setup(service => service.FormatPriceAsync(12m)).ReturnsAsync("$12.00");

        var component = new ExchangesWidgetsViewComponent(workContext.Object, storeContext.Object, factory.Object, Mock.Of<IOrderService>(),
            display.Object, Mock.Of<ICurrencyService>(), Mock.Of<IPriceFormatter>(), new CurrencySettings())
        {
            ViewComponentContext = new ViewComponentContext { ViewContext = new ViewContext { ViewData = new ViewDataDictionary(new EmptyModelMetadataProvider(), new ModelStateDictionary()) } }
        };

        var result = await component.InvokeAsync(CWWidgetsZones.WIDGET_EXCHANGES_FEES_FOR_CART, null!);

        var model = result.Should().BeOfType<ViewViewComponentResult>().Subject.ViewData!.Model.Should().BeOfType<ExchangesFeesModel>().Subject;
        model.Fees.Single().FeeAmountDisplay.Should().Be("$12.00");
        //nothing in the component can ask for the switch again
        typeof(ExchangesWidgetsViewComponent).GetConstructors().Single().GetParameters().Should().NotContain(parameter => parameter.ParameterType == typeof(ICWFeatureService));
    }
}
