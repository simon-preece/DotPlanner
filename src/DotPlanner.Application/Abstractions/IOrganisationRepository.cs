using DotPlanner.Domain.Entities;

namespace DotPlanner.Application.Abstractions;

public interface IOrganisationRepository
{
    Task<Organisation?> GetByIdAsync(Guid organisationId, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<Organisation>> ListForMemberAsync(Guid accountId, CancellationToken cancellationToken = default);

    Task SaveAsync(Organisation organisation, CancellationToken cancellationToken = default);
}