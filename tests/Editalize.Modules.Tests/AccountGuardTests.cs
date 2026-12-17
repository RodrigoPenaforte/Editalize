using Editalize.Modules.Identity.Application;

namespace Editalize.Modules.Tests;

public class AccountGuardTests
{
    [Fact]
    public void Last_active_owner_cannot_be_suspended()
    {
        Assert.False(AccountGuard.CanSuspend(targetIsActiveOwner: true, activeOwnerCount: 1));
    }

    [Fact]
    public void Another_owner_can_be_suspended_when_one_remains()
    {
        Assert.True(AccountGuard.CanSuspend(targetIsActiveOwner: true, activeOwnerCount: 2));
    }

    [Fact]
    public void Student_can_be_suspended()
    {
        Assert.True(AccountGuard.CanSuspend(targetIsActiveOwner: false, activeOwnerCount: 1));
    }
}
