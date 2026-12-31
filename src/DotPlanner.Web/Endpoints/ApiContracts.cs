using DotPlanner.Application.Integrations;
using DotPlanner.Domain.Enums;

namespace DotPlanner.Web.Endpoints;

public sealed record CreateOrganisationRequest(string Name);

public sealed record CreateWorkspaceRequest(string Name);

public sealed record CreateProjectRequest(string Name);

public sealed record CreateTaskRequest(string Title, string? Description = null, Guid? AssigneeAccountId = null);

public sealed record AddMemberRequest(Guid AccountId);

public sealed record ProjectAccessRequest(bool Restricted, IReadOnlyList<Guid> AllowedAccountIds);

public sealed record MoveTaskRequest(WorkflowColumn Column);

public sealed record AssignTaskRequest(Guid? AssigneeAccountId);

public sealed record OrganisationApiModel(Guid Id, string Name);

public sealed record WorkspaceApiModel(Guid Id, Guid OrganisationId, string Name);

public sealed record ProjectApiModel(Guid Id, Guid WorkspaceId, string Name);

public sealed record TaskApiModel(
    Guid Id,
    string Title,
    string Description,
    Guid? AssigneeAccountId,
    WorkflowColumn Column,
    DateTimeOffset CreatedAt);

public sealed record ProjectBoardApiModel(
    Guid ProjectId,
    string ProjectName,
    IReadOnlyList<WorkflowColumn> Columns,
    IReadOnlyList<TaskApiModel> Tasks);

public sealed record IssueIntegrationTokenRequest(string Name, IntegrationTokenPermissions Permissions);