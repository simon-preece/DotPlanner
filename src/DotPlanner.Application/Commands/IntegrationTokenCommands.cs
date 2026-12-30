using DotPlanner.Application.Abstractions;
using DotPlanner.Application.Authorization;
using DotPlanner.Application.Integrations;

namespace DotPlanner.Application.Commands;

public sealed record IssueIntegrationTokenCommand(
    Guid AccountId,
    Guid TeamId,
    string Name,
    IntegrationTokenPermissions Permissions);

public sealed record RevokeIntegrationTokenCommand(Guid AccountId, Guid TeamId, Guid TokenId);

public sealed class IssueIntegrationTokenHandler(ITeamRepository teams, IIntegrationTokenService tokens)
{
    public async Task<IssuedIntegrationToken> HandleAsync(
        IssueIntegrationTokenCommand command,
        CancellationToken cancellationToken = default)
    {
        var team = await teams.GetByIdAsync(command.TeamId, cancellationToken);
        if (team is null || !team.IsAdministrator(command.AccountId))
        {
            throw new TeamAccessDeniedException();
        }

        ArgumentException.ThrowIfNullOrWhiteSpace(command.Name);
        if (command.Name.Trim().Length > 200)
        {
            throw new ArgumentOutOfRangeException(nameof(command.Name), "Token name cannot exceed 200 characters.");
        }
        const IntegrationTokenPermissions allPermissions =
            IntegrationTokenPermissions.TeamRead |
            IntegrationTokenPermissions.WorkspaceRead |
            IntegrationTokenPermissions.ProjectRead |
            IntegrationTokenPermissions.TaskRead |
            IntegrationTokenPermissions.TaskWrite;
        if (command.Permissions == IntegrationTokenPermissions.None || (command.Permissions & ~allPermissions) != 0)
        {
            throw new ArgumentOutOfRangeException(nameof(command.Permissions), "At least one supported token permission is required.");
        }

        return await tokens.IssueAsync(
            team.Id,
            command.AccountId,
            command.Name.Trim(),
            command.Permissions,
            cancellationToken);
    }
}

public sealed class ListIntegrationTokensHandler(ITeamRepository teams, IIntegrationTokenService tokens)
{
    public async Task<IReadOnlyList<IntegrationTokenSummary>> HandleAsync(
        Guid accountId,
        Guid teamId,
        CancellationToken cancellationToken = default)
    {
        var team = await teams.GetByIdAsync(teamId, cancellationToken);
        if (team is null || !team.IsAdministrator(accountId))
        {
            throw new TeamAccessDeniedException();
        }

        return await tokens.ListForTeamAsync(teamId, cancellationToken);
    }
}

public sealed class RevokeIntegrationTokenHandler(ITeamRepository teams, IIntegrationTokenService tokens)
{
    public async Task<bool> HandleAsync(
        RevokeIntegrationTokenCommand command,
        CancellationToken cancellationToken = default)
    {
        var team = await teams.GetByIdAsync(command.TeamId, cancellationToken);
        if (team is null || !team.IsAdministrator(command.AccountId))
        {
            throw new TeamAccessDeniedException();
        }

        return await tokens.RevokeAsync(command.TeamId, command.TokenId, cancellationToken);
    }
}