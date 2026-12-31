namespace DotPlanner.Application.Integrations;

[Flags]
public enum IntegrationTokenPermissions
{
    None = 0,
    OrganisationRead = 1,
    WorkspaceRead = 2,
    ProjectRead = 4,
    TaskRead = 8,
    TaskWrite = 16
}

public sealed record IntegrationTokenSummary(
    Guid Id,
    Guid OrganisationId,
    Guid CreatedByAccountId,
    string Name,
    IntegrationTokenPermissions Permissions,
    DateTimeOffset CreatedAt,
    DateTimeOffset? RevokedAt);

public sealed record IssuedIntegrationToken(IntegrationTokenSummary Token, string Secret);

public sealed record ValidatedIntegrationToken(
    Guid Id,
    Guid OrganisationId,
    Guid CreatedByAccountId,
    string Name,
    IntegrationTokenPermissions Permissions);

public interface IIntegrationTokenService
{
    Task<IssuedIntegrationToken> IssueAsync(
        Guid organisationId,
        Guid createdByAccountId,
        string name,
        IntegrationTokenPermissions permissions,
        CancellationToken cancellationToken = default);

    Task<ValidatedIntegrationToken?> ValidateAsync(string secret, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<IntegrationTokenSummary>> ListForOrganisationAsync(
        Guid organisationId,
        CancellationToken cancellationToken = default);

    Task<bool> RevokeAsync(Guid organisationId, Guid tokenId, CancellationToken cancellationToken = default);
}