using AwesomeAssertions;
using Moq;
using Nop.Core.Domain.Directory;
using Nop.Core.Domain.Common;
using Nop.Plugin.CW.Core.Domain.Branches;
using Nop.Plugin.CW.Core.Services.Branches;
using Nop.Plugin.CW.Core.Services.PackNames;
using Nop.Plugin.Integration.Odoo;
using Nop.Plugin.Integration.Odoo.Models.Responses;
using Nop.Plugin.Integration.Odoo.Services;
using Nop.Services.Common;
using Nop.Services.Directory;
using NUnit.Framework;

namespace CW.Tests.Integration.Odoo;

/// <summary>
/// The branch sync saves a branch or its address only when an Odoo field differs, and names what changed; an
/// unchanged branch is counted skipped, not updated
/// </summary>
[TestFixture]
public class BranchSyncChangeTests
{
    private static OdooPartnerResponse Partner() => new()
    {
        Id = 501,
        Name = "Parramatta Branch",
        Street = "1 Church St",
        Street2 = null,
        City = "Parramatta",
        Zip = "2150",
        Phone = "02 9000 0000",
        Email = "parramatta@example.test",
        Active = true
    };

    private static Address SyncedAddress() => new()
    {
        Company = "Parramatta Branch",
        Address1 = "1 Church St",
        Address2 = null,
        City = "Parramatta",
        ZipPostalCode = "2150",
        CountryId = 13,
        StateProvinceId = 2,
        PhoneNumber = "02 9000 0000",
        Email = "parramatta@example.test"
    };

    [Test]
    public void A_branch_equal_to_its_contact_has_no_change()
    {
        var branch = new Branch { Name = "Parramatta Branch", Active = true, ParentBranchId = 7 };

        BranchSyncService.ApplyPartnerToBranch(branch, Partner(), 7).Should().BeEmpty();
    }

    [Test]
    public void A_branch_names_each_field_that_changed_in_order()
    {
        var branch = new Branch { Name = "Old name", Active = true, ParentBranchId = null };
        var partner = Partner();
        partner.Active = false;

        BranchSyncService.ApplyPartnerToBranch(branch, partner, 7).Should().Equal("name", "active", "parent");
        branch.Name.Should().Be("Parramatta Branch");
        branch.Active.Should().BeFalse();
        branch.ParentBranchId.Should().Be(7);
    }

    [Test]
    public void A_name_that_differs_only_in_case_is_a_change()
    {
        var branch = new Branch { Name = "PARRAMATTA BRANCH", Active = true, ParentBranchId = 7 };

        BranchSyncService.ApplyPartnerToBranch(branch, Partner(), 7).Should().Equal("name");
    }

    [Test]
    public void An_address_equal_to_its_contact_has_no_change()
    {
        BranchSyncService.ApplyPartnerToAddress(SyncedAddress(), Partner(), 13, 2).Should().BeEmpty();
    }

    [Test]
    public void An_empty_field_from_Odoo_against_a_null_column_is_no_change_and_the_null_stays()
    {
        var address = SyncedAddress();
        address.PhoneNumber = null;
        var partner = Partner();
        partner.Phone = string.Empty;
        partner.Street2 = string.Empty;

        BranchSyncService.ApplyPartnerToAddress(address, partner, 13, 2).Should().BeEmpty();
        address.PhoneNumber.Should().BeNull();
        address.Address2.Should().BeNull();
    }

    [Test]
    public void An_address_names_each_field_that_changed_in_order()
    {
        var address = new Address();

        BranchSyncService.ApplyPartnerToAddress(address, Partner(), 13, 2).Should()
            .Equal("company", "street", "city", "postcode", "country", "state", "phone", "email");
        address.Company.Should().Be("Parramatta Branch");
        address.Address1.Should().Be("1 Church St");
        address.CountryId.Should().Be(13);
        address.StateProvinceId.Should().Be(2);
    }

    [Test]
    public void The_names_typed_in_nop_are_never_written()
    {
        var address = SyncedAddress();
        address.FirstName = "Jane";
        address.LastName = "Doe";
        var partner = Partner();
        partner.Phone = "02 9111 1111";

        BranchSyncService.ApplyPartnerToAddress(address, partner, 13, 2).Should().Equal("phone");
        address.FirstName.Should().Be("Jane");
        address.LastName.Should().Be("Doe");
    }

    [Test]
    public void A_country_or_state_no_longer_matched_is_cleared_as_a_change()
    {
        var address = SyncedAddress();

        BranchSyncService.ApplyPartnerToAddress(address, Partner(), null, null).Should().Equal("country", "state");
        address.CountryId.Should().BeNull();
        address.StateProvinceId.Should().BeNull();
    }

    #region The whole run

    /// <summary>
    /// One Odoo store with one company (head office branch 7) and one delivery contact (branch 8), both already synced
    /// and equal to Odoo; country and state unmatched, so both are null on each side
    /// </summary>
    private sealed class Run
    {
        public readonly OdooPartnerResponse Company = new() { Id = 500, Name = "Head Office", Street = "9 George St", Active = true };
        public readonly OdooPartnerResponse Delivery = Partner();
        public readonly Branch HeadOffice = new() { Id = 7, Name = "Head Office", CardCode = "500", Active = true, StoreId = 1 };
        public readonly Branch Branch = new() { Id = 8, Name = "Parramatta Branch", CardCode = "501", Active = true, ParentBranchId = 7, StoreId = 1 };
        public readonly Address HeadOfficeAddress = new() { Id = 70, Company = "Head Office", Address1 = "9 George St" };
        public readonly Address BranchAddress = SyncedAddress();
        public readonly Mock<IBranchService> Branches = new();
        public readonly Mock<IAddressService> Addresses = new();
        public readonly Mock<IGenericAttributeService> Attributes = new();
        public readonly BranchSyncService Service;

        public Run()
        {
            BranchAddress.Id = 80;
            BranchAddress.CountryId = null;
            BranchAddress.StateProvinceId = null;

            var odoo = new Mock<IOdooApiService>();
            odoo.Setup(api => api.FetchStoresAsync())
                .ReturnsAsync(new List<OdooStoreResponse> { new() { Id = 1, Name = "Store", Active = true, CompanyIds = new List<int> { 500 } } });
            odoo.Setup(api => api.HasFieldAsync(It.IsAny<string>(), It.IsAny<string>())).ReturnsAsync(true);
            odoo.Setup(api => api.GetPartnersByIdsAsync(It.IsAny<IList<int>>())).ReturnsAsync(() => new OdooRecordPage<OdooPartnerResponse>([Company], []));
            odoo.Setup(api => api.GetDeliveryAddressesAsync(500, true)).ReturnsAsync(() => new OdooRecordPage<OdooPartnerResponse>([Delivery], []));

            var storeMap = new Mock<IOdooStoreMapService>();
            storeMap.Setup(map => map.GetNopStoreIdAsync(1)).ReturnsAsync(1);

            var countries = new Mock<ICountryService>();
            countries.Setup(service => service.GetAllCountriesAsync(It.IsAny<int>(), It.IsAny<bool>())).ReturnsAsync(new List<Country>());

            Branches.Setup(service => service.GetAllBranchesByStoreIdAsync(1)).ReturnsAsync(() => new List<Branch> { HeadOffice, Branch });
            Branches.Setup(service => service.GetAddressesByBranchIdAsync(7)).ReturnsAsync(() => new List<Address> { HeadOfficeAddress });
            Branches.Setup(service => service.GetAddressesByBranchIdAsync(8)).ReturnsAsync(() => new List<Address> { BranchAddress });

            Attributes.Setup(service => service.GetAttributeAsync(It.Is<Branch>(branch => branch.Id == 7), It.IsAny<string>(), It.IsAny<int>(), It.IsAny<int>()))
                .ReturnsAsync(70);
            Attributes.Setup(service => service.GetAttributeAsync(It.Is<Branch>(branch => branch.Id == 8), It.IsAny<string>(), It.IsAny<int>(), It.IsAny<int>()))
                .ReturnsAsync(80);

            Service = new BranchSyncService(odoo.Object, new Mock<IOdooLogService>().Object, storeMap.Object, Addresses.Object,
                countries.Object, new Mock<IStateProvinceService>().Object, Branches.Object,
                new Mock<IPackNameProvisioningService>().Object, Attributes.Object);
        }
    }

    [Test]
    public async Task A_run_where_nothing_changed_in_Odoo_saves_nothing_and_counts_both_skipped()
    {
        var run = new Run();

        var result = await run.Service.SyncAllBranchesAsync(1);

        result.Should().Match<BranchSyncResult>(r => r.Success && r.Created == 0 && r.Updated == 0 && r.Skipped == 2 && r.Processed == 2);
        run.Branches.Verify(service => service.UpdateBranchAsync(It.IsAny<Branch>()), Times.Never);
        run.Addresses.Verify(service => service.UpdateAddressAsync(It.IsAny<Address>()), Times.Never);
        run.Attributes.Verify(service => service.SaveAttributeAsync(It.IsAny<Branch>(), It.IsAny<string>(), It.IsAny<int>(), It.IsAny<int>()),
            Times.Never);
    }

    [Test]
    public async Task A_changed_phone_updates_only_that_address_and_counts_one_updated()
    {
        var run = new Run();
        run.Delivery.Phone = "02 9111 1111";

        var result = await run.Service.SyncAllBranchesAsync(1);

        result.Should().Match<BranchSyncResult>(r => r.Updated == 1 && r.Skipped == 1 && r.Processed == 2);
        run.Addresses.Verify(service => service.UpdateAddressAsync(run.BranchAddress), Times.Once);
        run.Addresses.Verify(service => service.UpdateAddressAsync(run.HeadOfficeAddress), Times.Never);
        run.Branches.Verify(service => service.UpdateBranchAsync(It.IsAny<Branch>()), Times.Never, "the branch itself did not change");
    }

    [Test]
    public async Task A_renamed_company_updates_its_head_office_and_counts_one_updated()
    {
        var run = new Run();
        run.Company.Name = "Head Office Pty Ltd";

        var result = await run.Service.SyncAllBranchesAsync(1);

        result.Should().Match<BranchSyncResult>(r => r.Updated == 1 && r.Skipped == 1);
        run.Branches.Verify(service => service.UpdateBranchAsync(run.HeadOffice), Times.Once);
        run.Addresses.Verify(service => service.UpdateAddressAsync(run.HeadOfficeAddress), Times.Once, "the company name is the address's company");
    }

    [Test]
    public async Task Recording_which_address_the_sync_keeps_is_not_a_change()
    {
        var run = new Run();
        run.Attributes.Setup(service => service.GetAttributeAsync(It.Is<Branch>(branch => branch.Id == 8), It.IsAny<string>(), It.IsAny<int>(), It.IsAny<int>()))
            .ReturnsAsync(0);

        var result = await run.Service.SyncAllBranchesAsync(1);

        run.Attributes.Verify(service => service.SaveAttributeAsync(run.Branch, OdooConstants.BranchAddressIdAttribute, 80, 0), Times.Once);
        result.Updated.Should().Be(0);
    }

    [Test]
    public async Task A_branch_whose_kept_address_was_removed_gets_a_new_one_and_counts_updated()
    {
        var run = new Run();
        run.Branches.Setup(service => service.GetAddressesByBranchIdAsync(8)).ReturnsAsync(new List<Address>());

        var result = await run.Service.SyncAllBranchesAsync(1);

        run.Addresses.Verify(service => service.InsertAddressAsync(It.Is<Address>(address => address.Company == "Parramatta Branch")), Times.Once);
        result.Updated.Should().Be(1);
    }

    #endregion
}
