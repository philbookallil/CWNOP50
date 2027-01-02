using System.Net;
using System.Text;
using System.Text.Json;
using AwesomeAssertions;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using Nop.Core.Domain.Common;
using Nop.Core.Domain.Directory;
using Nop.Plugin.CW.Core.Domain.Branches;
using Nop.Plugin.CW.Core.Services.Branches;
using Nop.Plugin.CW.Core.Services.PackNames;
using Nop.Plugin.Integration.Odoo.Domain;
using Nop.Plugin.Integration.Odoo.Services;
using Nop.Services.Common;
using Nop.Services.Directory;
using NUnit.Framework;

namespace CW.Tests.Integration.Odoo;

/// <summary>
/// Odoo lets a delivery address be saved without a name, and sends <c>false</c> for it. The branch sync gives its branch a
/// name of its own, and one contact it cannot read never stops the others. The whole run, against a fake Odoo that answers
/// over HTTP: one store with the company 500 "Acme" and its delivery addresses.
/// </summary>
[TestFixture]
public class BranchSyncUnnamedContactTests
{
    private const string Company = """{"id":500,"name":"Acme","street":"1 Main St","street2":false,"city":"Springfield","zip":"4000","state_id":false,"country_id":false,"phone":false,"email":false,"active":true}""";

    private static string Address(int id, string name, string street = "false", string city = "false", string active = "true",
        string addressType = "false") =>
        $$"""{"id":{{id}},"name":{{name}},"street":{{street}},"street2":false,"city":{{city}},"zip":false,"state_id":false,"country_id":false,"phone":false,"email":false,"active":{{active}},"estore_address_type":{{addressType}}}""";

    private sealed class FakeOdoo(string companies, string addresses) : HttpMessageHandler
    {
        public HttpRequestException? AddressesFailure { get; set; }

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var body = JsonDocument.Parse(await request.Content!.ReadAsStringAsync(cancellationToken)).RootElement;
            var path = request.RequestUri!.AbsolutePath;
            string answer;

            if (path.EndsWith("/estore.store/search_read"))
                answer = """[{"id":5,"name":"Example Store","active":true,"partner_link_ids":[500]}]""";
            else if (path.EndsWith("/res.partner/fields_get"))
                answer = """{"estore_address_type":{"type":"selection"}}""";
            else if (body.GetProperty("domain")[0][0].GetString() == "id")
                answer = companies;
            else
                answer = AddressesFailure is null ? addresses : throw AddressesFailure;

            return new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(answer, Encoding.UTF8, "application/json") };
        }
    }

    private sealed class Run
    {
        public readonly List<Branch> Branches = [];
        public readonly List<Address> Addresses = [];
        public readonly Dictionary<int, Address> AddressByBranch = [];
        public readonly List<string> Saved = [];
        public readonly Mock<IOdooLogService> Log = new();
        public FakeOdoo Odoo = null!;
        private readonly BranchSyncService _service;

        public Run(string companies, params string[] addresses)
        {
            OdooHas(companies, addresses);

            var protector = new OdooApiKeyProtector(new EphemeralDataProtectionProvider());
            var clients = new Mock<IHttpClientFactory>();
            clients.Setup(c => c.CreateClient(It.IsAny<string>())).Returns(() => new HttpClient(Odoo, disposeHandler: false));
            var api = new OdooApiService(clients.Object, new OdooSettings { OdooUrl = "https://odoo.test", ApiKeyProtected = protector.Protect("key") },
                protector, NullLogger<OdooApiService>.Instance);

            var storeMap = new Mock<IOdooStoreMapService>();
            storeMap.Setup(map => map.GetNopStoreIdAsync(5)).ReturnsAsync(50);

            var countries = new Mock<ICountryService>();
            countries.Setup(service => service.GetAllCountriesAsync(It.IsAny<int>(), It.IsAny<bool>())).ReturnsAsync(new List<Country>());

            var branches = new Mock<IBranchService>();
            branches.Setup(service => service.GetAllBranchesByStoreIdAsync(50)).ReturnsAsync(() => Branches.ToList());
            branches.Setup(service => service.GetAddressesByBranchIdAsync(It.IsAny<int>()))
                .ReturnsAsync((int id) => AddressByBranch.TryGetValue(id, out var address) ? new List<Address> { address } : new List<Address>());
            branches.Setup(service => service.InsertBranchAsync(It.IsAny<Branch>()))
                .Callback((Branch branch) => { branch.Id = 100 + Branches.Count; Branches.Add(branch); });
            branches.Setup(service => service.InsertBranchAddressAsync(It.IsAny<Branch>(), It.IsAny<Address>()))
                .Callback((Branch branch, Address address) => AddressByBranch[branch.Id] = address);
            branches.Setup(service => service.UpdateBranchAsync(It.IsAny<Branch>())).Callback((Branch branch) => Saved.Add(branch.Name));

            var addressService = new Mock<IAddressService>();
            addressService.Setup(service => service.InsertAddressAsync(It.IsAny<Address>())).Callback((Address address) => Addresses.Add(address));

            _service = new BranchSyncService(api, Log.Object, storeMap.Object, addressService.Object, countries.Object,
                new Mock<IStateProvinceService>().Object, branches.Object, new Mock<IPackNameProvisioningService>().Object,
                new Mock<IGenericAttributeService>().Object);
        }

        public void OdooHas(string companies, params string[] addresses) => Odoo = new FakeOdoo($"[{companies}]", $"[{string.Join(",", addresses)}]");

        public Task<BranchSyncResult> SyncAsync() => _service.SyncAllBranchesAsync(1);

        public IEnumerable<string> Messages(string level) => Log.Invocations
            .Where(call => call.Method.Name == level).Select(call => (string)call.Arguments[0]);

        public IEnumerable<string?> FullMessages(string level) => Log.Invocations
            .Where(call => call.Method.Name == level).Select(call => (string?)call.Arguments[2]);
    }

    private const string Warning = nameof(IOdooLogService.WarningAsync);
    private const string Error = nameof(IOdooLogService.ErrorAsync);

    [Test]
    public async Task An_address_without_a_name_becomes_a_branch_named_after_its_company_and_city()
    {
        var run = new Run(Company, Address(301, "false", "\"5 Queen St\"", "\"Brisbane\""), Address(302, "\"Depot\""));

        var result = await run.SyncAsync();

        run.Branches.Select(branch => branch.Name).Should().Equal("Acme", "Acme - Brisbane", "Depot");
        run.Addresses.Select(address => address.Company).Should().Equal("Acme", "Acme - Brisbane", "Depot");
        result.Created.Should().Be(3);
        run.Messages(Error).Should().BeEmpty();
    }

    [Test]
    public async Task The_log_asks_for_the_name_once_per_address_without_one()
    {
        var run = new Run(Company, Address(301, "false", city: "\"Brisbane\""), Address(302, "\"Depot\""));

        await run.SyncAsync();

        run.Messages(Warning).Should().ContainSingle().Which.Should().Contain("301").And.Contain("'Acme - Brisbane'");
    }

    [TestCase("\" \"", "\"Brisbane\"", "\"5 Queen St\"", "Acme - Brisbane")]
    [TestCase("\"\"", "\" Brisbane \"", "false", "Acme - Brisbane")]
    [TestCase("false", "false", "\"5 Queen St\"", "Acme - 5 Queen St")]
    [TestCase("false", "\" \"", "\"5 Queen St\"", "Acme - 5 Queen St")]
    [TestCase("false", "false", "false", "Acme - Odoo 301")]
    public async Task The_name_comes_from_the_city_then_the_street_then_the_Odoo_id(string name, string city, string street, string expected)
    {
        var run = new Run(Company, Address(301, name, street, city));

        await run.SyncAsync();

        run.Branches[1].Name.Should().Be(expected);
    }

    [Test]
    public async Task A_second_sync_changes_nothing_and_asks_for_the_name_again()
    {
        var run = new Run(Company, Address(301, "false", city: "\"Brisbane\""));
        await run.SyncAsync();

        var result = await run.SyncAsync();

        result.Should().Match<BranchSyncResult>(r => r.Created == 0 && r.Updated == 0 && r.Skipped == 2);
        run.Saved.Should().BeEmpty();
        run.Messages(Warning).Should().HaveCount(2);
    }

    [Test]
    public async Task A_name_typed_later_in_Odoo_renames_the_branch_and_ends_the_warning()
    {
        var run = new Run(Company, Address(301, "false", city: "\"Brisbane\""));
        await run.SyncAsync();
        run.OdooHas(Company, Address(301, "\"Depot\"", city: "\"Brisbane\""));

        var result = await run.SyncAsync();

        result.Should().Match<BranchSyncResult>(r => r.Updated == 1 && r.Skipped == 1);
        run.Branches[1].Name.Should().Be("Depot");
        run.AddressByBranch[run.Branches[1].Id].Company.Should().Be("Depot");
        run.Messages(Warning).Should().ContainSingle();
    }

    [TestCase("true")]
    [TestCase("false")]
    public async Task A_name_emptied_in_Odoo_leaves_the_branch_its_name(string active)
    {
        var run = new Run(Company, Address(301, "\"Depot\"", city: "\"Brisbane\""));
        await run.SyncAsync();
        run.OdooHas(Company, Address(301, "false", city: "\"Brisbane\"", active: active));

        await run.SyncAsync();

        run.Branches[1].Name.Should().Be("Depot");
        run.AddressByBranch[run.Branches[1].Id].Company.Should().Be("Depot");
        run.Branches[1].Active.Should().Be(active == "true");
        run.Messages(Warning).Should().HaveCount(active == "true" ? 1 : 0, "an archived contact needs no name");
    }

    [Test]
    public async Task An_address_of_the_eStore_or_an_archived_one_without_a_name_makes_no_branch_and_no_warning()
    {
        var run = new Run(Company, Address(301, "false", addressType: "\"packname\""), Address(302, "false", active: "false"));

        var result = await run.SyncAsync();

        run.Branches.Should().ContainSingle();
        result.Skipped.Should().Be(2);
        run.Messages(Warning).Should().BeEmpty();
        run.Messages(Error).Should().BeEmpty();
    }

    [Test]
    public async Task A_company_without_a_name_is_named_after_its_store()
    {
        var run = new Run(Company.Replace("\"Acme\"", "false"), Address(302, "\"Depot\""));

        await run.SyncAsync();

        run.Branches.Select(branch => branch.Name).Should().Equal("Example Store - Springfield", "Depot");
    }

    [TestCase("zip", "4000")]
    [TestCase("country_id", "13")]
    public async Task An_address_that_cannot_be_read_is_reported_and_the_others_are_synced(string field, string unreadable)
    {
        var run = new Run(Company, Address(301, "\"Broken\"").Replace($"\"{field}\":false", $"\"{field}\":{unreadable}"), Address(302, "\"Depot\""));

        var result = await run.SyncAsync();

        run.Branches.Select(branch => branch.Name).Should().Equal("Acme", "Depot");
        run.Messages(Error).Should().ContainSingle().Which.Should().Contain("301").And.Contain("Acme").And.Contain($"$.{field}");
        result.Should().Match<BranchSyncResult>(r => r.Created == 2 && r.Skipped == 1);
    }

    [Test]
    public async Task A_company_that_cannot_be_read_is_not_reported_as_missing_from_Odoo()
    {
        var run = new Run(Company.Replace("\"4000\"", "4000"), Address(302, "\"Depot\""));

        var result = await run.SyncAsync();

        run.Branches.Should().BeEmpty();
        run.Messages(Error).Should().ContainSingle().Which.Should().Contain("500").And.Contain("Example Store").And.Contain("$.zip");
        run.Messages(Warning).Should().BeEmpty();
        result.Skipped.Should().Be(1);
    }

    [Test]
    public async Task A_failed_request_logs_what_caused_it_and_the_details()
    {
        var run = new Run(Company);
        run.Odoo.AddressesFailure = new HttpRequestException("An error occurred while sending the request.", new IOException("The response ended prematurely."));

        await run.SyncAsync();

        run.Messages(Error).Should().ContainSingle().Which.Should().Contain("'Acme' (ID 500)")
            .And.EndWith("An error occurred while sending the request. The response ended prematurely.");
        run.FullMessages(Error).Single().Should().Contain(nameof(HttpRequestException)).And.Contain(nameof(IOException));
    }

    [Test]
    public async Task A_failure_without_a_cause_logs_its_reason_once()
    {
        var run = new Run(Company);
        run.Odoo.AddressesFailure = new HttpRequestException("No such host is known.");

        await run.SyncAsync();

        run.Messages(Error).Should().ContainSingle().Which.Should().EndWith("(ID 500): No such host is known.");
    }
}
