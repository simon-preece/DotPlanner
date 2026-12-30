namespace DotPlanner.Application.Integrations;

[Flags]
public enum IntegrationTokenPermissions
{
    None = 0,
    TeamRead = 1,
    WorkspaceRead = 2,
    ProjectRead = 4,
    TaskRead = 8,
    TaskWrite = 16
}

public sealed record IntegrationTokenSummary(
    Guid Id,
    Guid TeamId,
    Guid CreatedByAccountId,
    string Name,
    IntegrationTokenPermissions Permissions,
    DateTimeOffset CreatedAt,
    DateTimeOffset? RevokedAt);

public sealed record IssuedIntegrationToken(IntegrationTokenSummary Token, string Secret);

public sealed record ValidatedIntegrationToken(
    Guid Id,
    Guid TeamId,
    Guid CreatedByAccountId,
    string Name,
    IntegrationTokenPermissions Permissions);

public interface IIntegrationTokenService
{
    Task<IssuedIntegrationToken> IssueAsync(
        Guid teamId,
        Guid createdByAccountId,
        string name,
        IntegrationTokenPermissions permissions,
        CancellationToken cancellationToken = default);

    Task<ValidatedIntegrationToken?> ValidateAsync(string secret, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<IntegrationTokenSummary>> ListForTeamAsync(
        Guid teamId,
        CancellationToken cancellationToken = default);

    Task<bool> RevokeAsync(Guid teamId, Guid tokenId, CancellationToken cancellationToken = default);
}