using AwesomeAssertions;
using Nop.Core.Domain.Common;
using Nop.Plugin.Integration.Odoo.Services;
using NUnit.Framework;

namespace CW.Tests.Integration.Odoo;

/// <summary>
/// Which branch address the branch sync keeps in step with the branch's Odoo contact: the one it recorded on the
/// branch while that is still one of its addresses; with nothing recorded, the oldest; with the recorded one removed,
/// none, so the sync makes a new one
/// </summary>
[TestFixture]
public class BranchAddressMarkerTests
{
    private static readonly Address Oldest = new() { Id = 11 };
    private static readonly Address Recorded = new() { Id = 12 };
    private static readonly Address Newest = new() { Id = 13 };

    [Test]
    public void The_recorded_address_is_kept_when_it_is_not_the_oldest()
    {
        BranchSyncService.SelectMaintainedAddress([Oldest, Recorded, Newest], Recorded.Id).Should().BeSameAs(Recorded);
    }

    [Test]
    public void A_recorded_address_no_longer_on_the_branch_gives_a_new_one()
    {
        //the oldest left is most likely an address an admin added in nop: it is not taken over
        BranchSyncService.SelectMaintainedAddress([Oldest, Newest], Recorded.Id).Should().BeNull();
    }

    [Test]
    public void Nothing_recorded_takes_the_oldest()
    {
        BranchSyncService.SelectMaintainedAddress([Oldest, Recorded, Newest], 0).Should().BeSameAs(Oldest);
    }

    [TestCase(0)]
    [TestCase(12)]
    public void A_branch_without_addresses_has_none(int recordedAddressId)
    {
        BranchSyncService.SelectMaintainedAddress([], recordedAddressId).Should().BeNull();
    }
}
