using AwesomeAssertions;
using Moq;
using Nop.Core.Domain.Orders;
using Nop.Plugin.CW.Core.Areas.Admin.Models.Exchanges;
using Nop.Plugin.CW.Core.Areas.Admin.Validators.Exchanges;
using Nop.Plugin.CW.Core.BusinessLogic;
using Nop.Plugin.CW.Core.Domain.Exchanges;
using Nop.Plugin.CW.Core.Domain.Exchanges.DTOs;
using Nop.Plugin.CW.Core.Services.Exchanges;
using Nop.Services.Localization;
using Nop.Services.Orders;
using NUnit.Framework;

namespace CW.Tests.Core.Validators;

/// <summary>
/// The fees must stay under the credit a return gives, except when the return is rejected or cancelled and gives none
/// </summary>
[TestFixture]
public class ReturnFeesOfRejectedReturnTests
{
    private static async Task<bool> FeesAreRefusedAsync(ReturnRequestStatus status, decimal credit, decimal fee)
    {
        var returnRequestService = new Mock<IReturnRequestService>();
        returnRequestService.Setup(service => service.GetReturnRequestByIdAsync(7)).ReturnsAsync(new ReturnRequest { Id = 7, Quantity = 1 });

        var exchangeService = new Mock<IExchangeService>();
        exchangeService.Setup(service => service.GetReturnRequestItemAsync(7)).ReturnsAsync(new ReturnRequestItem { ReturnRequestId = 7 });
        exchangeService.Setup(service => service.CalculateExchangeFeeAmountsForItemAsync(It.IsAny<ReturnRequestItem>(), It.IsAny<ReturnRequest>()))
            .ReturnsAsync(fee > 0 ? [new ExchangeFeeAmount { Amount = fee }] : []);

        var exchangesLogic = new Mock<IExchangesLogic>();
        exchangesLogic.Setup(logic => logic.DetermineExchangeCreditNoteAmountAsync(It.IsAny<ReturnRequest>())).ReturnsAsync(credit);

        var localizationService = new Mock<ILocalizationService>();
        localizationService.Setup(service => service.GetResourceAsync(It.IsAny<string>())).ReturnsAsync("text");

        var validator = new ReturnExchangeRequestValidator(returnRequestService.Object, exchangeService.Object, exchangesLogic.Object, localizationService.Object);
        var model = new CWReturnRequestModel
        {
            Id = 7,
            Quantity = 1,
            ReturnRequestReasonId = 1,
            ExchangeModeId = (int)ExchangeReturnMode.CreditNote,
            ReturnRequestStatusId = (int)status
        };

        return (await validator.ValidateAsync(model)).Errors.Any(error => error.PropertyName == nameof(CWReturnRequestModel.AdditionalFeeAmount));
    }

    [TestCase(ReturnRequestStatus.RequestRejected, 0, 0)]
    [TestCase(ReturnRequestStatus.Cancelled, 0, 0)]
    [TestCase(ReturnRequestStatus.RequestRejected, 10, 25)]
    [TestCase(ReturnRequestStatus.ReturnAuthorized, 30, 25)]
    public async Task The_return_can_be_saved(ReturnRequestStatus status, decimal credit, decimal fee)
    {
        (await FeesAreRefusedAsync(status, credit, fee)).Should().BeFalse();
    }

    [TestCase(ReturnRequestStatus.ReturnAuthorized, 0, 0)]
    [TestCase(ReturnRequestStatus.ReturnAuthorized, 25, 25)]
    [TestCase(ReturnRequestStatus.Received, 10, 25)]
    public async Task Fees_that_take_the_whole_credit_are_still_refused(ReturnRequestStatus status, decimal credit, decimal fee)
    {
        (await FeesAreRefusedAsync(status, credit, fee)).Should().BeTrue();
    }
}
