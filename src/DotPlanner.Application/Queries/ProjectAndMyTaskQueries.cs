using DotPlanner.Application.Abstractions;
using DotPlanner.Application.Authorization;
using DotPlanner.Domain.Entities;

namespace DotPlanner.Application.Queries;

public sealed record GetProjectBoardQuery(Guid AccountId, Guid ProjectId) : IRequest<ProjectBoardView>;

public sealed record GetMyTasksQuery(Guid AccountId) : IRequest<IReadOnlyList<TaskSummary>>;

public sealed record ProjectBoardView(Project Project, Board Board, Guid OrganisationId);

public sealed record TaskSummary(
    Guid OrganisationId,
    Guid TaskId,
    Guid ProjectId,
    string ProjectName,
    Guid WorkspaceId,
    string WorkspaceName,
    string Title,
    string Description,
    Domain.Enums.WorkflowColumn Column);

public sealed class GetProjectBoardHandler(ProjectAccessResolver access) : IRequestHandler<GetProjectBoardQuery, ProjectBoardView>
{
    public async Task<ProjectBoardView> HandleAsync(
        GetProjectBoardQuery query,
        CancellationToken cancellationToken = default)
    {
        var accessibleProject = await access.RequireAccessibleProjectDetailsAsync(query.AccountId, query.ProjectId, cancellationToken);
        return new ProjectBoardView(accessibleProject.Project, accessibleProject.Project.Board, accessibleProject.OrganisationId);
    }
}

public sealed class GetMyTasksHandler(
    IOrganisationRepository organisations,
    IWorkspaceRepository workspaces,
    IProjectRepository projects) : IRequestHandler<GetMyTasksQuery, IReadOnlyList<TaskSummary>>
{
    public async Task<IReadOnlyList<TaskSummary>> HandleAsync(
        GetMyTasksQuery query,
        CancellationToken cancellationToken = default)
    {
        var result = new List<TaskSummary>();
        var memberOrganisations = await organisations.ListForMemberAsync(query.AccountId, cancellationToken);
        foreach (var organisation in memberOrganisations)
        {
            var organisationWorkspaces = await workspaces.ListByOrganisationAsync(organisation.Id, cancellationToken);
            foreach (var workspace in organisationWorkspaces.Where(workspace => workspace.IsMember(query.AccountId)))
            {
                var workspaceProjects = await projects.ListByWorkspaceAsync(workspace.Id, cancellationToken);
                foreach (var project in workspaceProjects.Where(project => project.CanBeViewedBy(query.AccountId, isWorkspaceMember: true)))
                {
                    result.AddRange(project.Board.Tasks
                        .Where(task => task.AssigneeAccountId == query.AccountId)
                        .Select(task => new TaskSummary(
                            organisation.Id,
                            task.Id,
                            project.Id,
                            project.Name,
                            workspace.Id,
                            workspace.Name,
                            task.Title,
                            task.Description,
                            task.Column)));
                }
            }
        }

        return result;
    }
}