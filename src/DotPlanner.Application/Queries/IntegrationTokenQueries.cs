using DotPlanner.Application.Abstractions;
using DotPlanner.Application.Authorization;
using DotPlanner.Application.Integrations;

namespace DotPlanner.Application.Queries;

public sealed record ListIntegrationTokensQuery(Guid AccountId, Guid OrganisationId) : IRequest<IReadOnlyList<IntegrationTokenSummary>>;

public sealed class ListIntegrationTokensHandler(IOrganisationRepository organisations, IIntegrationTokenService tokens)
    : IRequestHandler<ListIntegrationTokensQuery, IReadOnlyList<IntegrationTokenSummary>>
{
    public async Task<IReadOnlyList<IntegrationTokenSummary>> HandleAsync(
        ListIntegrationTokensQuery query,
        CancellationToken cancellationToken = default)
    {
        var organisation = await organisations.GetByIdAsync(query.OrganisationId, cancellationToken);
        if (organisation is null || !organisation.IsAdministrator(query.AccountId))
        {
            throw new OrganisationAccessDeniedException();
        }

        return await tokens.ListForOrganisationAsync(query.OrganisationId, cancellationToken);
    }
}