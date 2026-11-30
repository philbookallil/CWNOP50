using System.Text.Json;
using AwesomeAssertions;
using Nop.Plugin.Integration.Odoo.Services;
using NUnit.Framework;

namespace CW.Tests.Integration.Odoo;

/// <summary>
/// Odoo's JSON-2 API sends a many-to-one as <c>[id, name]</c>, or <c>false</c> when it is empty. The print-name
/// attribute of the companies is read this way, each attribute once however many companies name it.
/// </summary>
[TestFixture]
public class Many2OneIdsTests
{
    #region Utilities

    private const string Field = "cp_print_name_attribute_id";

    private static IList<int> Read(string json) =>
        OdooApiService.Many2OneIds(JsonSerializer.Deserialize<List<JsonElement>>(json)!, Field);

    #endregion

    #region Reading

    [Test]
    public void A_pair_reads_as_its_id()
    {
        Read("""[ { "id": 1, "cp_print_name_attribute_id": [9, "Print Name"] } ]""")
            .Should().Equal(9);
    }

    [Test]
    public void False_reads_as_no_id()
    {
        Read("""[ { "id": 1, "cp_print_name_attribute_id": false } ]""")
            .Should().BeEmpty();
    }

    [Test]
    public void A_record_without_the_field_reads_as_no_id()
    {
        Read("""[ { "id": 1 } ]""")
            .Should().BeEmpty();
    }

    [Test]
    public void Two_companies_naming_one_attribute_read_as_one_id()
    {
        Read("""
            [
                { "id": 1, "cp_print_name_attribute_id": [9, "Print Name"] },
                { "id": 2, "cp_print_name_attribute_id": [9, "Print Name"] }
            ]
            """)
            .Should().Equal(9);
    }

    [Test]
    public void Two_companies_naming_different_attributes_read_as_both_ids()
    {
        Read("""
            [
                { "id": 1, "cp_print_name_attribute_id": [9, "Print Name"] },
                { "id": 2, "cp_print_name_attribute_id": false },
                { "id": 3, "cp_print_name_attribute_id": [12, "Name Tag"] }
            ]
            """)
            .Should().BeEquivalentTo(new[] { 9, 12 });
    }

    [Test]
    public void No_companies_read_as_no_id()
    {
        Read("[]").Should().BeEmpty();
    }

    #endregion
}
