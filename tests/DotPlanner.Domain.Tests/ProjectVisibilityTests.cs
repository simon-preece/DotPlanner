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
    public void OrganisationMembershipIsScopedToItsOrganisation()
    {
        var accountId = Guid.NewGuid();
        var firstOrganisation = new Organisation(Guid.NewGuid(), "First");
        var secondOrganisation = new Organisation(Guid.NewGuid(), "Second");

        Assert.True(firstOrganisation.AddMember(accountId));
        Assert.False(firstOrganisation.AddMember(accountId));

        Assert.True(firstOrganisation.IsMember(accountId));
        Assert.False(secondOrganisation.IsMember(accountId));
    }
}