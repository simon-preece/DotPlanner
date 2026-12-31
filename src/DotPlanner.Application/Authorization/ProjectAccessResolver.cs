using DotPlanner.Application.Abstractions;
using DotPlanner.Domain.Entities;

namespace DotPlanner.Application.Authorization;

public sealed class ProjectAccessResolver(
    IOrganisationRepository organisations,
    IWorkspaceRepository workspaces,
    IProjectRepository projects)
{
    public async Task<Project> RequireAccessibleProjectAsync(
        Guid accountId,
        Guid projectId,
        CancellationToken cancellationToken = default)
    {
        var project = await projects.GetByIdAsync(projectId, cancellationToken);
        if (project is null)
        {
            throw new ProjectAccessDeniedException();
        }

        var workspace = await workspaces.GetByIdAsync(project.WorkspaceId, cancellationToken);
        if (workspace is null)
        {
            throw new ProjectAccessDeniedException();
        }

        var organisation = await organisations.GetByIdAsync(workspace.OrganisationId, cancellationToken);
        if (organisation is null || !organisation.IsMember(accountId) || !project.CanBeViewedBy(accountId, workspace.IsMember(accountId)))
        {
            throw new ProjectAccessDeniedException();
        }

        return project;
    }
}