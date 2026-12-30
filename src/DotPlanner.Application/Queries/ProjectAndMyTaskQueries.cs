using DotPlanner.Application.Abstractions;
using DotPlanner.Application.Authorization;
using DotPlanner.Domain.Entities;

namespace DotPlanner.Application.Queries;

public sealed record ProjectBoardView(Project Project, Board Board);

public sealed record TaskSummary(
    Guid TeamId,
    Guid TaskId,
    Guid ProjectId,
    string ProjectName,
    Guid WorkspaceId,
    string WorkspaceName,
    string Title,
    string Description,
    Domain.Enums.WorkflowColumn Column);

public sealed class GetProjectBoardHandler(ProjectAccessResolver access)
{
    public async Task<ProjectBoardView> HandleAsync(
        Guid accountId,
        Guid projectId,
        CancellationToken cancellationToken = default)
    {
        var project = await access.RequireAccessibleProjectAsync(accountId, projectId, cancellationToken);
        return new ProjectBoardView(project, project.Board);
    }
}

public sealed class GetMyTasksHandler(
    ITeamRepository teams,
    IWorkspaceRepository workspaces,
    IProjectRepository projects)
{
    public async Task<IReadOnlyList<TaskSummary>> HandleAsync(
        Guid accountId,
        CancellationToken cancellationToken = default)
    {
        var result = new List<TaskSummary>();
        var memberTeams = await teams.ListForMemberAsync(accountId, cancellationToken);
        foreach (var team in memberTeams)
        {
            var teamWorkspaces = await workspaces.ListByTeamAsync(team.Id, cancellationToken);
            foreach (var workspace in teamWorkspaces.Where(workspace => workspace.IsMember(accountId)))
            {
                var workspaceProjects = await projects.ListByWorkspaceAsync(workspace.Id, cancellationToken);
                foreach (var project in workspaceProjects.Where(project => project.CanBeViewedBy(accountId, isWorkspaceMember: true)))
                {
                    result.AddRange(project.Board.Tasks
                        .Where(task => task.AssigneeAccountId == accountId)
                        .Select(task => new TaskSummary(
                            team.Id,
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