using System.Net;
using System.Text;
using System.Text.Json;
using AwesomeAssertions;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using Nop.Plugin.Integration.Odoo.Domain;
using Nop.Plugin.Integration.Odoo.Services;
using NUnit.Framework;

namespace CW.Tests.Integration.Odoo;

/// <summary>
/// The product read brings the departments of a product that has only archived ones, from a fake Odoo that leaves archived records out of every list
/// of ids unless the request says otherwise, as Odoo does.
/// </summary>
[TestFixture]
public class OdooProductDepartmentReadTests
{
    private const int Archived = 21;
    private const int ArchivedVariant = 421;

    private sealed class FakeOdoo(Dictionary<int, int[]> departments) : HttpMessageHandler
    {
        public int Requests { get; private set; }
        public bool SecondReadFails { get; init; }

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            request.RequestUri!.AbsolutePath.Should().Be("/json/2/product.template/search_read");
            if (++Requests == 2 && SecondReadFails)
                return new HttpResponseMessage(HttpStatusCode.ServiceUnavailable) { Content = new StringContent("{}") };

            var body = JsonDocument.Parse(await request.Content!.ReadAsStringAsync(cancellationToken)).RootElement;
            var fields = body.GetProperty("fields").EnumerateArray().Select(f => f.GetString()!).ToHashSet();
            var archivedToo = body.TryGetProperty("context", out var context) && !context.GetProperty("active_test").GetBoolean();
            var ids = body.GetProperty("domain").EnumerateArray().Where(c => c[0].GetString() == "id")
                .SelectMany(c => c[2].EnumerateArray().Select(id => id.GetInt32())).ToList();

            var rows = departments.Where(p => ids.Count == 0 || ids.Contains(p.Key)).Select(p => new Dictionary<string, object>
            {
                ["id"] = p.Key,
                ["estore_department_ids"] = p.Value.Where(d => archivedToo || d != Archived),
                ["product_variant_ids"] = new[] { 420, ArchivedVariant }.Where(v => archivedToo || v != ArchivedVariant)
            }.Where(field => fields.Contains(field.Key)).ToDictionary());

            return new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(JsonSerializer.Serialize(rows), Encoding.UTF8, "application/json") };
        }
    }

    private static OdooApiService Service(FakeOdoo odoo)
    {
        var protector = new OdooApiKeyProtector(new EphemeralDataProtectionProvider());
        var clients = new Mock<IHttpClientFactory>();
        clients.Setup(c => c.CreateClient(It.IsAny<string>())).Returns(() => new HttpClient(odoo, disposeHandler: false));

        return new OdooApiService(clients.Object, new OdooSettings { OdooUrl = "https://odoo.test", ApiKeyProtected = protector.Protect("key") },
            protector, NullLogger<OdooApiService>.Instance);
    }

    [Test]
    public async Task A_product_with_only_archived_departments_has_them_and_no_archived_variant()
    {
        var odoo = new FakeOdoo(new() { [42] = [Archived], [43] = [20, Archived], [44] = [] });

        var products = (await Service(odoo).FetchProductsAsync()).Records;

        products.Select(p => string.Join(",", p.DepartmentIds)).Should().Equal("21", "20", "");
        products.Should().OnlyContain(p => p.ProductVariantIds.SequenceEqual(new[] { 420 }));
        odoo.Requests.Should().Be(2, "one more read for the whole page");
    }

    [TestCase(false)]
    [TestCase(true)]
    public async Task A_page_where_no_product_lacks_departments_needs_no_second_read(bool hasProducts)
    {
        var odoo = new FakeOdoo(hasProducts ? new() { [43] = [20, Archived] } : []);

        (await Service(odoo).FetchProductsAsync()).Records.Should().HaveCount(hasProducts ? 1 : 0);

        odoo.Requests.Should().Be(1);
    }

    [Test]
    public async Task A_page_whose_departments_cannot_be_read_is_not_answered()
    {
        var odoo = new FakeOdoo(new() { [42] = [Archived] }) { SecondReadFails = true };

        var act = () => Service(odoo).FetchProductsAsync();

        await act.Should().ThrowAsync<OdooApiException>();
    }
}
