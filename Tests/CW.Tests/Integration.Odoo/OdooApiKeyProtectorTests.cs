using AwesomeAssertions;
using Microsoft.AspNetCore.DataProtection;
using Nop.Plugin.Integration.Odoo.Services;
using NUnit.Framework;

namespace CW.Tests.Integration.Odoo;

/// <summary>
/// The Odoo API key is stored protected (Data Protection, "dp1:" prefix), never in plain text, and a stored value this
/// server cannot read is told apart from no key at all
/// </summary>
[TestFixture]
public class OdooApiKeyProtectorTests
{
    private OdooApiKeyProtector _protector = null!;

    [SetUp]
    public void SetUp() => _protector = new OdooApiKeyProtector(new EphemeralDataProtectionProvider());

    [Test]
    public void A_key_is_stored_with_the_prefix_and_without_the_key_in_it_and_reads_back()
    {
        var stored = _protector.Protect("secret-key-123");

        stored.Should().StartWith(OdooApiKeyProtector.CurrentFormatPrefix);
        stored.Should().NotContain("secret-key-123");
        _protector.TryUnprotect(stored, out var key).Should().BeTrue();
        key.Should().Be("secret-key-123");
        _protector.CanRead(stored).Should().BeTrue();
    }

    [Test]
    public void No_key_stays_empty_and_reads_as_no_key()
    {
        _protector.Protect(string.Empty).Should().BeEmpty();
        _protector.Protect(null!).Should().BeEmpty();

        _protector.TryUnprotect(string.Empty, out var key).Should().BeTrue();
        key.Should().BeEmpty();
        _protector.CanRead(string.Empty).Should().BeFalse("there is no key to use");
    }

    [TestCase("plain-key-without-prefix")]
    [TestCase("dp1:")]
    [TestCase("dp1:not-a-protected-value")]
    public void A_value_that_was_not_written_here_cannot_be_read_and_does_not_throw(string stored)
    {
        _protector.TryUnprotect(stored, out var key).Should().BeFalse();
        key.Should().BeEmpty();
        _protector.CanRead(stored).Should().BeFalse();
    }

    [Test]
    public void A_key_saved_with_another_key_ring_cannot_be_read()
    {
        var elsewhere = new OdooApiKeyProtector(new EphemeralDataProtectionProvider()).Protect("secret-key-123");

        _protector.CanRead(elsewhere).Should().BeFalse();
    }

    [Test]
    public void A_damaged_value_cannot_be_read()
    {
        var stored = _protector.Protect("secret-key-123") + "x";

        _protector.CanRead(stored).Should().BeFalse();
    }
}
