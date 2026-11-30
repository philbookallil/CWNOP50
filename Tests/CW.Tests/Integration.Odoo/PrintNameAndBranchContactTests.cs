using System.Text.Json;
using AwesomeAssertions;
using Nop.Plugin.Integration.Odoo.Models.Responses;
using Nop.Plugin.Integration.Odoo.Services;
using NUnit.Framework;

namespace CW.Tests.Integration.Odoo;

/// <summary>
/// Two rules the syncs read from Odoo's eStore fields: what <c>estore_print_name</c> asks of a product, and which
/// delivery contacts are branches (a contact marked with <c>estore_address_type</c> never is). Odoo sends <c>false</c>
/// for an empty field, which both responses read as empty.
/// </summary>
[TestFixture]
public class PrintNameAndBranchContactTests
{
    [TestCase(null, "None")]
    [TestCase("", "None")]
    [TestCase("none", "None")]
    [TestCase("optional", "Optional")]
    [TestCase("required", "Required")]
    [TestCase(" Required ", "Required")]
    [TestCase("OPTIONAL", "Optional")]
    public void A_known_print_name_value_is_read(string? value, string expected)
    {
        ProductSyncService.ParsePrintNameRequirement(value!).ToString().Should().Be(expected);
    }

    [TestCase("mandatory")]
    [TestCase("yes")]
    public void An_unknown_print_name_value_is_not_guessed(string value)
    {
        ProductSyncService.ParsePrintNameRequirement(value).HasValue.Should().BeFalse();
    }

    [TestCase(null)]
    [TestCase("")]
    [TestCase(" ")]
    public void A_contact_without_an_address_type_is_a_branch(string? addressType)
    {
        BranchSyncService.IsBranchContact(new OdooPartnerResponse { AddressType = addressType! }).Should().BeTrue();
    }

    [TestCase("packname")]
    [TestCase("branch_extra")]
    [TestCase("customer")]
    public void A_marked_contact_is_not_a_branch(string addressType)
    {
        BranchSyncService.IsBranchContact(new OdooPartnerResponse { AddressType = addressType }).Should().BeFalse();
    }

    [Test]
    public void The_address_type_reads_false_as_empty()
    {
        JsonSerializer.Deserialize<OdooPartnerResponse>("""{"id":1,"estore_address_type":false}""")!.AddressType.Should().BeNull();
        JsonSerializer.Deserialize<OdooPartnerResponse>("""{"id":1,"estore_address_type":"packname"}""")!.AddressType.Should().Be("packname");
    }

    [Test]
    public void The_print_name_reads_false_as_empty()
    {
        JsonSerializer.Deserialize<OdooProductResponse>("""{"id":1,"estore_print_name":false}""")!.PrintName.Should().BeNull();
        JsonSerializer.Deserialize<OdooProductResponse>("""{"id":1,"estore_print_name":"required"}""")!.PrintName.Should().Be("required");
    }
}
