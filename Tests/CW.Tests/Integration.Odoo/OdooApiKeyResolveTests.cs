using AwesomeAssertions;
using Microsoft.AspNetCore.DataProtection;
using Nop.Plugin.Integration.Odoo.Services;
using NUnit.Framework;

namespace CW.Tests.Integration.Odoo;

/// <summary>
/// The key every Odoo call sends: the stored value read back; a stored value this server cannot read fails the call
/// with a message that says to enter the key again
/// </summary>
[TestFixture]
public class OdooApiKeyResolveTests
{
    private OdooApiKeyProtector _protector = null!;

    [SetUp]
    public void SetUp() => _protector = new OdooApiKeyProtector(new EphemeralDataProtectionProvider());

    [Test]
    public void A_readable_key_is_sent_as_it_was_saved()
    {
        OdooApiService.ResolveApiKey(_protector, _protector.Protect("secret-key-123")).Should().Be("secret-key-123");
    }

    [Test]
    public void No_key_sends_none()
    {
        OdooApiService.ResolveApiKey(_protector, string.Empty).Should().BeEmpty();
    }

    [Test]
    public void A_key_this_server_cannot_read_fails_the_call_and_says_what_to_do()
    {
        var act = () => OdooApiService.ResolveApiKey(_protector, "plain-key-left-by-an-earlier-version");

        act.Should().Throw<OdooApiException>()
            .Which.Message.Should().Be(OdooApiKeyProtector.UnreadableMessage);
    }
}
