using DotPlanner.Domain.Entities;

namespace DotPlanner.Application.Abstractions;

public interface ITeamRepository
{
    Task<Team?> GetByIdAsync(Guid teamId, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<Team>> ListForMemberAsync(Guid accountId, CancellationToken cancellationToken = default);

    Task SaveAsync(Team team, CancellationToken cancellationToken = default);
}