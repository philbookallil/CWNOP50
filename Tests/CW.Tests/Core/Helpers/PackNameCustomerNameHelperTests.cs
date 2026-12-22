using AwesomeAssertions;
using Nop.Plugin.CW.Core.Helpers;
using NUnit.Framework;

namespace CW.Tests.Core.Helpers;

/// <summary>
/// The name of the packname created for a customer: their own name, then the e-mail, then the username
/// </summary>
[TestFixture]
public class PackNameCustomerNameHelperTests
{
    [TestCase("Ann", "Lee", "ann@example.com", "ann", "Ann Lee")]
    [TestCase("Ann", null, "ann@example.com", "ann", "Ann")]
    [TestCase(null, "Lee", "ann@example.com", "ann", "Lee")]
    [TestCase(null, null, "ann@example.com", "ann", "ann@example.com")]
    [TestCase("", " ", "ann@example.com", "ann", "ann@example.com")]
    [TestCase(null, null, null, "ann", "ann")]
    [TestCase(null, null, "", "ann", "ann")]
    [TestCase(null, null, null, null, "")]
    public void The_name_falls_back_to_the_e_mail_and_then_the_username(string? firstName, string? lastName, string? email, string? username, string expected)
    {
        PackNameCustomerNameHelper.GetName(firstName, lastName, email, username).Should().Be(expected);
    }

    [Test]
    public void A_name_longer_than_a_packname_can_hold_is_cut()
    {
        PackNameCustomerNameHelper.GetName(new string('a', 300), "Lee", null, null).Should().Be(new string('a', 255));
    }
}
