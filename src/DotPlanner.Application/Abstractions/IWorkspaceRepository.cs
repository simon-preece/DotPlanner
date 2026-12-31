using DotPlanner.Domain.Entities;

namespace DotPlanner.Application.Abstractions;

public interface IWorkspaceRepository
{
    Task<Workspace?> GetByIdAsync(Guid workspaceId, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<Workspace>> ListByOrganisationAsync(Guid organisationId, CancellationToken cancellationToken = default);

    Task SaveAsync(Workspace workspace, CancellationToken cancellationToken = default);
}