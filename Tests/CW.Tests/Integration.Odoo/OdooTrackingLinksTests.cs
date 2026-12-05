using AwesomeAssertions;
using Nop.Plugin.Integration.Odoo.Services;
using NUnit.Framework;

namespace CW.Tests.Integration.Odoo;

/// <summary>
/// The tracking link of a con note: Odoo's own http(s) link, else the courier's address from the Configure page with
/// the number escaped into it, else none. Nothing but http and https may ever become a link.
/// </summary>
[TestFixture]
public class OdooTrackingLinksTests
{
    private static readonly IReadOnlyDictionary<string, string> Table =
        OdooTrackingLinks.ParseTable("Aramex | https://aramex.example/track?n={0}\r\nBroken line\r\nStar Track|http://star.example/{0}/details{x");

    [Test]
    public void Odoo_own_web_link_wins()
    {
        OdooTrackingLinks.For("Aramex", "CN1", "https://odoo.example/track/CN1", Table).Should().Be("https://odoo.example/track/CN1");
        OdooTrackingLinks.For(null!, "CN1", " HTTP://odoo.example/CN1 ", null!).Should().Be("HTTP://odoo.example/CN1");
    }

    [TestCase("javascript:alert(1)")]
    [TestCase("data:text/html,hi")]
    [TestCase("//odoo.example/CN1")]
    [TestCase("ftp://odoo.example/CN1")]
    public void A_link_from_Odoo_that_is_not_http_is_ignored(string odooUrl)
    {
        OdooTrackingLinks.For("Aramex", "CN1", odooUrl, Table).Should().Be("https://aramex.example/track?n=CN1");
        OdooTrackingLinks.For("Nobody", "CN1", odooUrl, Table).Should().BeNull();
    }

    [Test]
    public void The_courier_matches_whatever_its_case_and_spaces_and_the_number_is_escaped()
    {
        OdooTrackingLinks.For("  aramex ", "A 1/2&b", null!, Table).Should().Be("https://aramex.example/track?n=A%201%2F2%26b");
    }

    [Test]
    public void An_address_with_a_stray_brace_builds_without_throwing()
    {
        OdooTrackingLinks.For("Star Track", "CN9", null!, Table).Should().Be("http://star.example/CN9/details{x");
    }

    [Test]
    public void No_courier_match_or_no_number_gives_no_link()
    {
        OdooTrackingLinks.For("Other", "CN1", null!, Table).Should().BeNull();
        OdooTrackingLinks.For("Aramex", " ", null!, Table).Should().BeNull();
        OdooTrackingLinks.For(null!, "CN1", null!, Table).Should().BeNull();
        OdooTrackingLinks.ParseTable(null!).Should().BeEmpty();
    }

    [Test]
    public void The_first_line_of_a_courier_wins()
    {
        OdooTrackingLinks.ParseTable("A | https://one.example/{0}\nA | https://two.example/{0}")["a"].Should().Be("https://one.example/{0}");
    }

    [Test]
    public void The_setting_is_refused_line_by_line_unless_each_line_is_a_name_a_bar_and_a_web_address_with_the_number()
    {
        OdooTrackingLinks.ValidateTable("Aramex | https://aramex.example/{0}\r\n\r\nStar | http://star.example/?n={0}").Should().BeEmpty();
        OdooTrackingLinks.ValidateTable(null!).Should().BeEmpty();

        var errors = OdooTrackingLinks.ValidateTable("No bar here\n| https://x.example/{0}\nAramex | https://aramex.example/\nEvil | javascript:alert('{0}')");

        errors.Should().HaveCount(4);
        errors[0].Should().StartWith("Line 1 ");
        errors[1].Should().StartWith("Line 2 ");
        errors[2].Should().StartWith("Line 3 ");
        errors[3].Should().StartWith("Line 4 ");
    }
}
