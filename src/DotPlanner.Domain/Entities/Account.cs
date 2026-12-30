namespace DotPlanner.Domain.Entities;

public sealed class Account
{
    public Account(Guid id, string displayName)
    {
        DomainValidation.NonEmptyId(id, nameof(id));
        Id = id;
        DisplayName = DomainValidation.RequiredName(displayName, nameof(displayName));
    }

    public Guid Id { get; }

    public string DisplayName { get; }
}