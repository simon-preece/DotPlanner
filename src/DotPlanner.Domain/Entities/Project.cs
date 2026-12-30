namespace DotPlanner.Domain.Entities;

public sealed class Project
{
    private readonly HashSet<Guid> _restrictedAccountIds = [];

    public Project(Guid id, Guid workspaceId, string name)
    {
        DomainValidation.NonEmptyId(id, nameof(id));
        DomainValidation.NonEmptyId(workspaceId, nameof(workspaceId));
        Id = id;
        WorkspaceId = workspaceId;
        Name = DomainValidation.RequiredName(name, nameof(name));
        Board = new Board();
    }

    public Guid Id { get; }

    public Guid WorkspaceId { get; }

    public string Name { get; }

    public Board Board { get; }

    public bool HasRestrictedAccess { get; private set; }

    public IReadOnlySet<Guid> RestrictedAccountIds => _restrictedAccountIds;

    public bool CanBeViewedBy(Guid accountId, bool isWorkspaceMember) =>
        isWorkspaceMember && (!HasRestrictedAccess || _restrictedAccountIds.Contains(accountId));

    public void RestrictAccessTo(IEnumerable<Guid> accountIds)
    {
        ArgumentNullException.ThrowIfNull(accountIds);
        var restrictedAccountIds = accountIds.ToArray();
        foreach (var accountId in restrictedAccountIds)
        {
            DomainValidation.NonEmptyId(accountId, nameof(accountIds));
        }

        _restrictedAccountIds.Clear();
        _restrictedAccountIds.UnionWith(restrictedAccountIds);
        HasRestrictedAccess = true;
    }

    public void ClearAccessRestriction()
    {
        _restrictedAccountIds.Clear();
        HasRestrictedAccess = false;
    }
}