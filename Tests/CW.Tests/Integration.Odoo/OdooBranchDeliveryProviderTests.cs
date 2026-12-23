using AwesomeAssertions;
using Moq;
using Nop.Core.Domain.Common;
using Nop.Data;
using Nop.Plugin.CW.Core.Domain.Branches;
using Nop.Plugin.Integration.Odoo;
using Nop.Plugin.Integration.Odoo.Domain;
using Nop.Plugin.Integration.Odoo.Services;
using Nop.Services.Common;
using NUnit.Framework;

namespace CW.Tests.Integration.Odoo;

/// <summary>
/// Which stores deliver orders without a packname only to the customer's branch, and to which address
/// </summary>
[TestFixture]
public class OdooBranchDeliveryProviderTests
{
    private int _recorded;
    private OdooBranchDeliveryProvider _provider = null!;

    [SetUp]
    public void SetUp()
    {
        _recorded = 90;

        var mappings = new Mock<IRepository<OdooStoreMapping>>();
        mappings.Setup(mock => mock.Table).Returns(new[] { new OdooStoreMapping { OdooStoreId = 1, NopStoreId = 5 } }.AsQueryable());

        var attributes = new Mock<IGenericAttributeService>();
        attributes.Setup(mock => mock.GetAttributeAsync<int>(It.IsAny<Branch>(), OdooConstants.BranchAddressIdAttribute, 0, 0)).ReturnsAsync(() => _recorded);

        var addresses = new Mock<IAddressService>();
        addresses.Setup(mock => mock.GetAddressByIdAsync(90)).ReturnsAsync(new Address { Id = 90 });

        _provider = new OdooBranchDeliveryProvider(addresses.Object, attributes.Object, new OdooStoreMapService(mappings.Object));
    }

    [TestCase(5, true)]
    [TestCase(1, false)]
    public async Task Only_a_store_linked_to_Odoo_is_limited(int nopStoreId, bool limited) =>
        (await _provider.AppliesToStoreAsync(nopStoreId)).Should().Be(limited);

    [Test]
    public async Task The_address_is_the_one_the_branch_sync_keeps() =>
        (await _provider.GetBranchAddressAsync(new Branch { Id = 3, CardCode = "26" })).Id.Should().Be(90);

    [TestCase("26", 0)]
    [TestCase("26", 91)]
    [TestCase("NORTH", 90)]
    [TestCase(null, 90)]
    public async Task A_branch_Odoo_does_not_know_or_whose_address_is_gone_has_none(string? cardCode, int recorded)
    {
        _recorded = recorded;

        (await _provider.GetBranchAddressAsync(new Branch { Id = 3, CardCode = cardCode })).Should().BeNull();
    }
}
