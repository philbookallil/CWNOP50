using AwesomeAssertions;
using Moq;
using Nop.Core.Domain.Common;
using Nop.Plugin.CW.Core.Domain.Branches;
using Nop.Plugin.CW.Core.Services.Branches;
using NUnit.Framework;

namespace CW.Tests.Core.Services.Branches;

/// <summary>
/// The address a customer of a branch is given: the branch's own, otherwise the nearest parent branch's. The search runs
/// over the service's own lookups of one branch and of one branch's address, which a partial mock answers.
/// </summary>
[TestFixture]
public class BranchServiceTests
{
    private readonly Branch _root = new() { Id = 5, StoreId = 1, Name = "Harbour" };
    private readonly Address _rootAddress = new() { Id = 22, Address1 = "200 Collins Street" };

    private Mock<BranchService> _service;

    [SetUp]
    public void SetUp()
    {
        //the search reads nothing but the two virtual lookups below, so the repositories are never touched
        _service = new Mock<BranchService>(MockBehavior.Loose, new object[11]) { CallBase = true };

        //a branch or an address no test names is not there; the later setups win for the ids they name
        _service.Setup(service => service.GetBranchByIdAsync(It.IsAny<int>())).ReturnsAsync((Branch)null);
        _service.Setup(service => service.GetDefaultShipAddressByBranchIdAsync(It.IsAny<int>())).ReturnsAsync((Address)null);

        _service.Setup(service => service.GetBranchByIdAsync(_root.Id)).ReturnsAsync(_root);
        _service.Setup(service => service.GetDefaultShipAddressByBranchIdAsync(_root.Id)).ReturnsAsync(_rootAddress);
    }

    [Test]
    public async Task The_branchs_own_address_comes_first()
    {
        var address = await _service.Object.GetNearestDefaultShipAddressAsync(_root);

        address.Should().BeSameAs(_rootAddress);
        _service.Verify(service => service.GetBranchByIdAsync(It.IsAny<int>()), Times.Never);
    }

    [Test]
    public async Task A_branch_without_an_address_gives_the_nearest_parent_branchs()
    {
        var child = new Branch { Id = 8, StoreId = 1, ParentBranchId = 6 };
        var middle = new Branch { Id = 6, StoreId = 1, ParentBranchId = _root.Id };
        _service.Setup(service => service.GetBranchByIdAsync(6)).ReturnsAsync(middle);

        var address = await _service.Object.GetNearestDefaultShipAddressAsync(child);

        address.Should().BeSameAs(_rootAddress);
        _service.Verify(service => service.GetDefaultShipAddressByBranchIdAsync(8), Times.Once);
        _service.Verify(service => service.GetDefaultShipAddressByBranchIdAsync(6), Times.Once);
    }

    [Test]
    public async Task A_parents_address_is_not_taken_when_a_nearer_branch_has_one()
    {
        var child = new Branch { Id = 8, StoreId = 1, ParentBranchId = _root.Id };
        var childAddress = new Address { Id = 30 };
        _service.Setup(service => service.GetDefaultShipAddressByBranchIdAsync(8)).ReturnsAsync(childAddress);

        var address = await _service.Object.GetNearestDefaultShipAddressAsync(child);

        address.Should().BeSameAs(childAddress);
        _service.Verify(service => service.GetDefaultShipAddressByBranchIdAsync(_root.Id), Times.Never);
    }

    [Test]
    public async Task A_deleted_branch_on_the_way_is_passed_over()
    {
        var child = new Branch { Id = 8, StoreId = 1, ParentBranchId = 6 };
        var deletedParent = new Branch { Id = 6, StoreId = 1, ParentBranchId = _root.Id, Deleted = true };
        _service.Setup(service => service.GetBranchByIdAsync(6)).ReturnsAsync(deletedParent);
        _service.Setup(service => service.GetDefaultShipAddressByBranchIdAsync(6)).ReturnsAsync(new Address { Id = 23 });

        var address = await _service.Object.GetNearestDefaultShipAddressAsync(child);

        address.Should().BeSameAs(_rootAddress);
        _service.Verify(service => service.GetDefaultShipAddressByBranchIdAsync(6), Times.Never);
    }

    [Test]
    public async Task A_parent_loop_ends_the_search()
    {
        var looped = new Branch { Id = 8, StoreId = 1, ParentBranchId = 9 };
        var other = new Branch { Id = 9, StoreId = 1, ParentBranchId = 8 };
        _service.Setup(service => service.GetBranchByIdAsync(8)).ReturnsAsync(looped);
        _service.Setup(service => service.GetBranchByIdAsync(9)).ReturnsAsync(other);

        //without the guard the walk would never end; failing beats hanging the run
        var lookups = 0;
        _service.Setup(service => service.GetDefaultShipAddressByBranchIdAsync(It.IsIn(8, 9)))
            .Callback(() => { if (++lookups > 5) throw new InvalidOperationException("the parent walk did not stop"); })
            .ReturnsAsync((Address)null);

        var address = await _service.Object.GetNearestDefaultShipAddressAsync(looped);

        address.Should().BeNull();
        lookups.Should().Be(2);
    }

    [Test]
    public async Task No_address_up_the_branch_tree_gives_none()
    {
        _service.Setup(service => service.GetDefaultShipAddressByBranchIdAsync(_root.Id)).ReturnsAsync((Address)null);
        var child = new Branch { Id = 8, StoreId = 1, ParentBranchId = _root.Id };

        (await _service.Object.GetNearestDefaultShipAddressAsync(child)).Should().BeNull();
    }

    [Test]
    public async Task A_parent_that_no_longer_exists_ends_the_search()
    {
        var child = new Branch { Id = 8, StoreId = 1, ParentBranchId = 77 };

        (await _service.Object.GetNearestDefaultShipAddressAsync(child)).Should().BeNull();
        _service.Verify(service => service.GetBranchByIdAsync(77), Times.Once);
    }

    [Test]
    public async Task No_branch_gives_no_address()
    {
        (await _service.Object.GetNearestDefaultShipAddressAsync(null)).Should().BeNull();
        _service.Verify(service => service.GetDefaultShipAddressByBranchIdAsync(It.IsAny<int>()), Times.Never);
    }
}
