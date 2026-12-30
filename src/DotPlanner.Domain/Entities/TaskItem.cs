using DotPlanner.Domain.Enums;

namespace DotPlanner.Domain.Entities;

public sealed class TaskItem
{
    private TaskItem(
        Guid id,
        string title,
        string? description,
        Guid? assigneeAccountId,
        WorkflowColumn column,
        DateTimeOffset createdAt)
    {
        DomainValidation.NonEmptyId(id, nameof(id));
        ValidateAssignee(assigneeAccountId);
        if (!Enum.IsDefined(column))
        {
            throw new ArgumentOutOfRangeException(nameof(column), column, "The workflow column is not supported.");
        }

        Id = id;
        Title = DomainValidation.RequiredName(title, nameof(title));
        Description = (description ?? string.Empty).Trim();
        if (Description.Length > 10000)
        {
            throw new ArgumentOutOfRangeException(nameof(description), "Description cannot exceed 10000 characters.");
        }
        AssigneeAccountId = assigneeAccountId;
        Column = column;
        CreatedAt = createdAt;
    }

    public Guid Id { get; }

    public string Title { get; }

    public string Description { get; }

    public Guid? AssigneeAccountId { get; private set; }

    public WorkflowColumn Column { get; private set; }

    public DateTimeOffset CreatedAt { get; }

    internal static TaskItem Create(Guid id, string title, string? description, Guid? assigneeAccountId) =>
        new(id, title, description, assigneeAccountId, WorkflowColumn.Backlog, DateTimeOffset.UtcNow);

    internal static TaskItem Rehydrate(
        Guid id,
        string title,
        string? description,
        Guid? assigneeAccountId,
        WorkflowColumn column,
        DateTimeOffset createdAt) =>
        new(id, title, description, assigneeAccountId, column, createdAt);

    internal void MoveTo(WorkflowColumn column)
    {
        if (!Enum.IsDefined(column))
        {
            throw new ArgumentOutOfRangeException(nameof(column), column, "The workflow column is not supported.");
        }

        Column = column;
    }

    internal void AssignTo(Guid? accountId)
    {
        ValidateAssignee(accountId);
        AssigneeAccountId = accountId;
    }

    private static void ValidateAssignee(Guid? accountId)
    {
        if (accountId == Guid.Empty)
        {
            throw new ArgumentException("Assignee identifier cannot be empty.", nameof(accountId));
        }
    }
}