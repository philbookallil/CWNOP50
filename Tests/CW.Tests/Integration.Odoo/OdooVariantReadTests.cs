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
/// Every variant of an Odoo product is read, however many it has, from a fake Odoo that answers <c>search_read</c> as Odoo
/// does: by the domain, in the order asked for, up to the limit.
/// </summary>
[TestFixture]
public class OdooVariantReadTests
{
    private sealed class FakeOdoo(List<(int Id, int Template)> variants) : HttpMessageHandler
    {
        public List<JsonElement> Requests { get; } = [];
        public Action<int> BeforeAnswer { get; set; } = _ => { };

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            request.RequestUri!.AbsolutePath.Should().Be("/json/2/product.product/search_read");
            var body = JsonDocument.Parse(await request.Content!.ReadAsStringAsync(cancellationToken)).RootElement;
            Requests.Add(body);
            BeforeAnswer(Requests.Count);

            var rows = variants.AsEnumerable();
            foreach (var condition in body.GetProperty("domain").EnumerateArray())
            {
                var value = condition[2].GetInt32();
                rows = (condition[0].GetString(), condition[1].GetString()) switch
                {
                    ("product_tmpl_id", "=") => rows.Where(v => v.Template == value),
                    ("id", ">") => rows.Where(v => v.Id > value),
                    _ => throw new InvalidOperationException($"unexpected condition {condition}")
                };
            }

            body.GetProperty("order").GetString().Should().Be("id");
            var page = rows.OrderBy(v => v.Id).Take(body.GetProperty("limit").GetInt32()).Select(v => new { id = v.Id, active = true }).ToList();

            return new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(JsonSerializer.Serialize(page), Encoding.UTF8, "application/json") };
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

    /// <summary>The variants of template 42, their ids mixed with those of another template</summary>
    private static List<(int Id, int Template)> Variants(int count) =>
        Enumerable.Range(1, count).SelectMany(i => new[] { (i * 2, 42), (i * 2 + 1, 43) }).Reverse().ToList();

    [TestCase(0, 1)]
    [TestCase(5, 1)]
    [TestCase(99, 1)]
    [TestCase(100, 2)]
    [TestCase(200, 3)]
    [TestCase(250, 3)]
    public async Task Every_variant_is_read_once(int count, int requests)
    {
        var odoo = new FakeOdoo(Variants(count));

        var read = await Service(odoo).GetProductVariantsAsync(42);

        read.Select(v => v.Id).Should().Equal(Enumerable.Range(1, count).Select(i => i * 2));
        odoo.Requests.Should().HaveCount(requests);
    }

    [Test]
    public async Task A_variant_archived_between_two_reads_hides_no_other()
    {
        var variants = Variants(250);
        var odoo = new FakeOdoo(variants);
        odoo.BeforeAnswer = request =>
        {
            if (request == 2)
                variants.Remove((10, 42));
        };

        var read = await Service(odoo).GetProductVariantsAsync(42);

        read.Select(v => v.Id).Should().Equal(Enumerable.Range(1, 250).Select(i => i * 2));
    }

    [Test]
    public async Task A_read_that_fails_half_way_gives_no_half_list()
    {
        var odoo = new FakeOdoo(Variants(250));
        odoo.BeforeAnswer = request =>
        {
            if (request == 3)
                throw new HttpRequestException("connection lost");
        };

        var act = () => Service(odoo).GetProductVariantsAsync(42);

        await act.Should().ThrowAsync<HttpRequestException>();
    }

    [Test]
    public async Task Each_picture_is_asked_for_once()
    {
        var odoo = new FakeOdoo(Variants(5));

        await Service(odoo).GetProductVariantsAsync(42);

        odoo.Requests[0].GetProperty("fields").EnumerateArray().Select(f => f.GetString()).Where(f => f!.Contains("image"))
            .Should().Equal("image_variant_1920");
    }
}
