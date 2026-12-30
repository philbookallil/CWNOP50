using System.Net;
using System.Reflection;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using AwesomeAssertions;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using Nop.Plugin.Integration.Odoo.Domain;
using Nop.Plugin.Integration.Odoo.Models.Responses;
using Nop.Plugin.Integration.Odoo.Services;
using NUnit.Framework;

namespace CW.Tests.Integration.Odoo;

/// <summary>
/// What each read asks Odoo for is what its response class holds. Odoo sends only the fields a request names, so a property
/// nobody asks for stays empty for ever, and a field with no property is read for nothing.
/// </summary>
[TestFixture]
public class OdooRequestedFieldsTests
{
    private sealed class EmptyOdoo : HttpMessageHandler
    {
        public List<JsonElement> Requests { get; } = [];

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Requests.Add(JsonDocument.Parse(await request.Content!.ReadAsStringAsync(cancellationToken)).RootElement);
            return new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent("[]", Encoding.UTF8, "application/json") };
        }
    }

    private static async Task<List<string>> FieldsAskedForAsync(Func<OdooApiService, Task> read)
    {
        var odoo = new EmptyOdoo();
        var protector = new OdooApiKeyProtector(new EphemeralDataProtectionProvider());
        var clients = new Mock<IHttpClientFactory>();
        clients.Setup(c => c.CreateClient(It.IsAny<string>())).Returns(() => new HttpClient(odoo, disposeHandler: false));

        await read(new OdooApiService(clients.Object, new OdooSettings { OdooUrl = "https://odoo.test", ApiKeyProtected = protector.Protect("key") },
            protector, NullLogger<OdooApiService>.Instance));

        return odoo.Requests.Should().ContainSingle().Subject.GetProperty("fields").EnumerateArray().Select(f => f.GetString()!).ToList();
    }

    private static List<string> FieldsOf(Type response) =>
        response.GetProperties().Select(p => p.GetCustomAttribute<JsonPropertyNameAttribute>()!.Name).ToList();

    private static IEnumerable<TestCaseData> Reads()
    {
        static TestCaseData Read<T>(Func<OdooApiService, Task> read) => new TestCaseData(read, typeof(T)).SetArgDisplayNames(typeof(T).Name);

        yield return Read<OdooProductResponse>(odoo => odoo.FetchProductsAsync());
        yield return Read<ProductVariantResponse>(odoo => odoo.GetProductVariantsAsync(42));
        yield return Read<ProductTemplateAttributeLineResponse>(odoo => odoo.GetProductTemplateAttributeLinesAsync(42));
        yield return Read<ProductTemplateAttributeValueResponse>(odoo => odoo.GetProductTemplateAttributeValuesAsync(42));
        yield return Read<ProductAttributeResponse>(odoo => odoo.GetProductAttributesAsync(42));
        yield return Read<OdooTaxResponse>(odoo => odoo.GetTaxesAsync());
        yield return Read<OdooStoreResponse>(odoo => odoo.FetchStoresAsync());
        yield return Read<OdooDepartmentResponse>(odoo => odoo.FetchDepartmentsAsync());
        yield return Read<OdooPartnerResponse>(odoo => odoo.GetDeliveryAddressesAsync(7, readAddressType: true));
    }

    [TestCaseSource(nameof(Reads))]
    public async Task A_read_asks_for_the_fields_its_class_holds(Func<OdooApiService, Task> read, Type response)
    {
        (await FieldsAskedForAsync(read)).Should().BeEquivalentTo(FieldsOf(response));
    }

    private static IEnumerable<TestCaseData> PartialReads()
    {
        static TestCaseData Read<T>(string name, Func<OdooApiService, Task> read) => new TestCaseData(read, typeof(T)).SetArgDisplayNames(name);

        yield return Read<OdooProductResponse>("archived products", odoo => odoo.FetchArchivedProductsAsync(100, 0));
        yield return Read<OdooPartnerResponse>("companies", odoo => odoo.GetPartnersByIdsAsync([7]));
        yield return Read<OdooPartnerResponse>("delivery addresses without the address type", odoo => odoo.GetDeliveryAddressesAsync(7, readAddressType: false));
    }

    [TestCaseSource(nameof(PartialReads))]
    public async Task A_read_of_part_of_a_class_asks_only_for_fields_it_holds(Func<OdooApiService, Task> read, Type response)
    {
        FieldsOf(response).Should().Contain(await FieldsAskedForAsync(read));
    }
}
