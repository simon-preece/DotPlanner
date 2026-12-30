namespace DotPlanner.Domain.Entities;

public sealed class Workspace
{
    private readonly HashSet<Guid> _memberAccountIds = [];

    public Workspace(Guid id, Guid teamId, string name)
    {
        DomainValidation.NonEmptyId(id, nameof(id));
        DomainValidation.NonEmptyId(teamId, nameof(teamId));
        Id = id;
        TeamId = teamId;
        Name = DomainValidation.RequiredName(name, nameof(name));
    }

    public Guid Id { get; }

    public Guid TeamId { get; }

    public string Name { get; }

    public IReadOnlySet<Guid> MemberAccountIds => _memberAccountIds;

    public bool IsMember(Guid accountId) => _memberAccountIds.Contains(accountId);

    public bool AddMember(Guid accountId)
    {
        DomainValidation.NonEmptyId(accountId, nameof(accountId));
        return _memberAccountIds.Add(accountId);
    }

    public bool RemoveMember(Guid accountId) => _memberAccountIds.Remove(accountId);
}