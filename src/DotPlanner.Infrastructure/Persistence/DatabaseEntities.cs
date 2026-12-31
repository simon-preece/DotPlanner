namespace DotPlanner.Infrastructure.Persistence;

public sealed class OrganisationRecord
{
    public Guid Id { get; set; }

    public string Name { get; set; } = string.Empty;

    public List<OrganisationMembershipRecord> Memberships { get; set; } = [];

    public List<WorkspaceRecord> Workspaces { get; set; } = [];
}

public sealed class OrganisationMembershipRecord
{
    public Guid OrganisationId { get; set; }

    public Guid AccountId { get; set; }

    public int Role { get; set; }

    public DateTimeOffset JoinedAt { get; set; }
}

public sealed class WorkspaceRecord
{
    public Guid Id { get; set; }

    public Guid OrganisationId { get; set; }

    public string Name { get; set; } = string.Empty;

    public OrganisationRecord Organisation { get; set; } = null!;

    public List<WorkspaceMembershipRecord> Memberships { get; set; } = [];

    public List<ProjectRecord> Projects { get; set; } = [];
}

public sealed class WorkspaceMembershipRecord
{
    public Guid WorkspaceId { get; set; }

    public Guid AccountId { get; set; }
}

public sealed class ProjectRecord
{
    public Guid Id { get; set; }

    public Guid WorkspaceId { get; set; }

    public string Name { get; set; } = string.Empty;

    public WorkspaceRecord Workspace { get; set; } = null!;

    public bool HasRestrictedAccess { get; set; }

    public List<ProjectRestrictionRecord> Restrictions { get; set; } = [];

    public List<TaskRecord> Tasks { get; set; } = [];
}

public sealed class ProjectRestrictionRecord
{
    public Guid ProjectId { get; set; }

    public Guid AccountId { get; set; }
}

public sealed class TaskRecord
{
    public Guid Id { get; set; }

    public Guid ProjectId { get; set; }

    public string Title { get; set; } = string.Empty;

    public string Description { get; set; } = string.Empty;

    public Guid? AssigneeAccountId { get; set; }

    public int Column { get; set; }

    public DateTimeOffset CreatedAt { get; set; }
}

public sealed class IntegrationTokenRecord
{
    public Guid Id { get; set; }

    public Guid OrganisationId { get; set; }

    public Guid CreatedByAccountId { get; set; }

    public string Name { get; set; } = string.Empty;

    public string TokenHash { get; set; } = string.Empty;

    public int Permissions { get; set; }

    public DateTimeOffset CreatedAt { get; set; }

    public DateTimeOffset? RevokedAt { get; set; }
}