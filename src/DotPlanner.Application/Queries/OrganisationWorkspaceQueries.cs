using DotPlanner.Application.Abstractions;
using DotPlanner.Application.Authorization;
using DotPlanner.Domain.Entities;

namespace DotPlanner.Application.Queries;

public sealed record OrganisationOverview(Organisation Organisation, IReadOnlyList<Workspace> Workspaces);

public sealed record WorkspaceOverview(Workspace Workspace, IReadOnlyList<Project> Projects);

public sealed class GetMyOrganisationsHandler(IOrganisationRepository organisations)
{
    public Task<IReadOnlyList<Organisation>> HandleAsync(Guid accountId, CancellationToken cancellationToken = default) =>
        organisations.ListForMemberAsync(accountId, cancellationToken);
}

public sealed class GetOrganisationOverviewHandler(IOrganisationRepository organisations, IWorkspaceRepository workspaces)
{
    public async Task<OrganisationOverview> HandleAsync(
        Guid accountId,
        Guid organisationId,
        CancellationToken cancellationToken = default)
    {
        var organisation = await organisations.GetByIdAsync(organisationId, cancellationToken);
        if (organisation is null || !organisation.IsMember(accountId))
        {
            throw new ProjectAccessDeniedException();
        }

        var visibleWorkspaces = (await workspaces.ListByOrganisationAsync(organisationId, cancellationToken))
            .Where(workspace => workspace.IsMember(accountId))
            .ToArray();
        return new OrganisationOverview(organisation, visibleWorkspaces);
    }
}

public sealed class GetWorkspaceOverviewHandler(
    IOrganisationRepository organisations,
    IWorkspaceRepository workspaces,
    IProjectRepository projects)
{
    public async Task<WorkspaceOverview> HandleAsync(
        Guid accountId,
        Guid workspaceId,
        CancellationToken cancellationToken = default)
    {
        var workspace = await workspaces.GetByIdAsync(workspaceId, cancellationToken);
        if (workspace is null)
        {
            throw new ProjectAccessDeniedException();
        }

        var organisation = await organisations.GetByIdAsync(workspace.OrganisationId, cancellationToken);
        if (organisation is null || !organisation.IsMember(accountId) || !workspace.IsMember(accountId))
        {
            throw new ProjectAccessDeniedException();
        }

        var visibleProjects = (await projects.ListByWorkspaceAsync(workspaceId, cancellationToken))
            .Where(project => project.CanBeViewedBy(accountId, isWorkspaceMember: true))
            .ToArray();
        return new WorkspaceOverview(workspace, visibleProjects);
    }
}