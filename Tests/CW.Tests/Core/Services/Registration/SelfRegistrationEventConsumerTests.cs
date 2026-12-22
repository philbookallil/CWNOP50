using AwesomeAssertions;
using Moq;
using Nop.Core.Domain.Customers;
using Nop.Plugin.CW.Core.Services.Registration;
using NUnit.Framework;

namespace CW.Tests.Core.Services.Registration;

/// <summary>
/// Only a registration that came through the storefront form leaves a choice to apply, and it is applied once
/// </summary>
[TestFixture]
public class SelfRegistrationEventConsumerTests
{
    private readonly CustomerRegisteredEvent _registered = new(new Customer { Id = 1048 });

    [Test]
    public async Task A_customer_registered_without_a_checked_choice_is_left_alone()
    {
        var service = new Mock<ISelfRegistrationService>();
        var context = new SelfRegistrationContext { Posted = new SelfRegistrationChoice(5, 0, 0) };

        await new SelfRegistrationEventConsumer(service.Object, context).HandleEventAsync(_registered);

        service.VerifyNoOtherCalls();
    }

    [Test]
    public async Task The_checked_choice_is_applied_once_to_the_registered_customer()
    {
        var service = new Mock<ISelfRegistrationService>();
        var choice = new SelfRegistrationChoice(5, 20, 30);
        var context = new SelfRegistrationContext { Choice = choice };
        var consumer = new SelfRegistrationEventConsumer(service.Object, context);

        await consumer.HandleEventAsync(_registered);
        await consumer.HandleEventAsync(_registered);

        service.Verify(registration => registration.ApplyAsync(_registered.Customer, choice), Times.Once);
        context.Choice.Should().BeNull();
    }
}
