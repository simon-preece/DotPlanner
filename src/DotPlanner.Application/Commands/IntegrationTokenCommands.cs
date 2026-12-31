using DotPlanner.Application.Abstractions;
using DotPlanner.Application.Authorization;
using DotPlanner.Application.Integrations;

namespace DotPlanner.Application.Commands;

public sealed record IssueIntegrationTokenCommand(
    Guid AccountId,
    Guid OrganisationId,
    string Name,
    IntegrationTokenPermissions Permissions);

public sealed record RevokeIntegrationTokenCommand(Guid AccountId, Guid OrganisationId, Guid TokenId);

public sealed class IssueIntegrationTokenHandler(IOrganisationRepository organisations, IIntegrationTokenService tokens)
{
    public async Task<IssuedIntegrationToken> HandleAsync(
        IssueIntegrationTokenCommand command,
        CancellationToken cancellationToken = default)
    {
        var organisation = await organisations.GetByIdAsync(command.OrganisationId, cancellationToken);
        if (organisation is null || !organisation.IsAdministrator(command.AccountId))
        {
            throw new OrganisationAccessDeniedException();
        }

        ArgumentException.ThrowIfNullOrWhiteSpace(command.Name);
        if (command.Name.Trim().Length > 200)
        {
            throw new ArgumentOutOfRangeException(nameof(command.Name), "Token name cannot exceed 200 characters.");
        }
        const IntegrationTokenPermissions allPermissions =
            IntegrationTokenPermissions.OrganisationRead |
            IntegrationTokenPermissions.WorkspaceRead |
            IntegrationTokenPermissions.ProjectRead |
            IntegrationTokenPermissions.TaskRead |
            IntegrationTokenPermissions.TaskWrite;
        if (command.Permissions == IntegrationTokenPermissions.None || (command.Permissions & ~allPermissions) != 0)
        {
            throw new ArgumentOutOfRangeException(nameof(command.Permissions), "At least one supported token permission is required.");
        }

        return await tokens.IssueAsync(
            organisation.Id,
            command.AccountId,
            command.Name.Trim(),
            command.Permissions,
            cancellationToken);
    }
}

public sealed class ListIntegrationTokensHandler(IOrganisationRepository organisations, IIntegrationTokenService tokens)
{
    public async Task<IReadOnlyList<IntegrationTokenSummary>> HandleAsync(
        Guid accountId,
        Guid organisationId,
        CancellationToken cancellationToken = default)
    {
        var organisation = await organisations.GetByIdAsync(organisationId, cancellationToken);
        if (organisation is null || !organisation.IsAdministrator(accountId))
        {
            throw new OrganisationAccessDeniedException();
        }

        return await tokens.ListForOrganisationAsync(organisationId, cancellationToken);
    }
}

public sealed class RevokeIntegrationTokenHandler(IOrganisationRepository organisations, IIntegrationTokenService tokens)
{
    public async Task<bool> HandleAsync(
        RevokeIntegrationTokenCommand command,
        CancellationToken cancellationToken = default)
    {
        var organisation = await organisations.GetByIdAsync(command.OrganisationId, cancellationToken);
        if (organisation is null || !organisation.IsAdministrator(command.AccountId))
        {
            throw new OrganisationAccessDeniedException();
        }

        return await tokens.RevokeAsync(command.OrganisationId, command.TokenId, cancellationToken);
    }
}