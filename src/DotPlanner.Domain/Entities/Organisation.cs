using DotPlanner.Domain.Enums;

namespace DotPlanner.Domain.Entities;

public sealed class Organisation
{
    private readonly Dictionary<Guid, OrganisationMembership> _memberships = [];

    public Organisation(Guid id, string name)
    {
        DomainValidation.NonEmptyId(id, nameof(id));
        Id = id;
        Name = DomainValidation.RequiredName(name, nameof(name));
    }

    public Guid Id { get; }

    public string Name { get; }

    public IReadOnlyCollection<OrganisationMembership> Memberships => _memberships.Values.ToArray();

    public bool IsMember(Guid accountId) => _memberships.ContainsKey(accountId);

    public bool IsAdministrator(Guid accountId) =>
        _memberships.TryGetValue(accountId, out var membership) && membership.Role == OrganisationRole.Administrator;

    public bool AddMember(Guid accountId, OrganisationRole role = OrganisationRole.Member)
    {
        DomainValidation.NonEmptyId(accountId, nameof(accountId));
        if (!Enum.IsDefined(role))
        {
            throw new ArgumentOutOfRangeException(nameof(role), role, "The Organisation role is not supported.");
        }

        return AddMembership(new OrganisationMembership(accountId, role, DateTimeOffset.UtcNow));
    }

    public bool AddMembership(OrganisationMembership membership)
    {
        ArgumentNullException.ThrowIfNull(membership);
        DomainValidation.NonEmptyId(membership.AccountId, nameof(membership));
        if (!Enum.IsDefined(membership.Role))
        {
            throw new ArgumentOutOfRangeException(nameof(membership), "The Organisation role is not supported.");
        }

        return _memberships.TryAdd(membership.AccountId, membership);
    }

    public bool RemoveMember(Guid accountId) => _memberships.Remove(accountId);
}