using DotPlanner.Domain.Entities;

namespace DotPlanner.Domain.Tests;

public sealed class ProjectVisibilityTests
{
    [Fact]
    public void VisibilityIsInheritedFromWorkspaceUntilProjectRestrictionIsEnabled()
    {
        var accountId = Guid.NewGuid();
        var otherAccountId = Guid.NewGuid();
        var project = new Project(Guid.NewGuid(), Guid.NewGuid(), "Roadmap");

        Assert.True(project.CanBeViewedBy(accountId, isWorkspaceMember: true));
        Assert.False(project.CanBeViewedBy(accountId, isWorkspaceMember: false));

        project.RestrictAccessTo([otherAccountId]);

        Assert.False(project.CanBeViewedBy(accountId, isWorkspaceMember: true));
        Assert.True(project.CanBeViewedBy(otherAccountId, isWorkspaceMember: true));
        Assert.False(project.CanBeViewedBy(otherAccountId, isWorkspaceMember: false));

        project.ClearAccessRestriction();

        Assert.True(project.CanBeViewedBy(accountId, isWorkspaceMember: true));
    }

    [Fact]
    public void TeamMembershipIsScopedToItsTeam()
    {
        var accountId = Guid.NewGuid();
        var firstTeam = new Team(Guid.NewGuid(), "First");
        var secondTeam = new Team(Guid.NewGuid(), "Second");

        Assert.True(firstTeam.AddMember(accountId));
        Assert.False(firstTeam.AddMember(accountId));

        Assert.True(firstTeam.IsMember(accountId));
        Assert.False(secondTeam.IsMember(accountId));
    }
}