using DotPlanner.Domain.Enums;

namespace DotPlanner.Domain.Entities;

public sealed class Board
{
    private readonly Dictionary<Guid, TaskItem> _tasks = [];

    public static IReadOnlyList<WorkflowColumn> Columns { get; } =
        Array.AsReadOnly([WorkflowColumn.Backlog, WorkflowColumn.InProgress, WorkflowColumn.Done]);

    public IReadOnlyCollection<TaskItem> Tasks => _tasks.Values.ToArray();

    public TaskItem? FindTask(Guid taskId) => _tasks.GetValueOrDefault(taskId);

    public TaskItem CreateTask(Guid id, string title, string? description = null, Guid? assigneeAccountId = null)
    {
        var task = TaskItem.Create(id, title, description, assigneeAccountId);
        AddTask(task);
        return task;
    }

    public TaskItem RehydrateTask(
        Guid id,
        string title,
        string? description,
        Guid? assigneeAccountId,
        WorkflowColumn column,
        DateTimeOffset createdAt)
    {
        var task = TaskItem.Rehydrate(id, title, description, assigneeAccountId, column, createdAt);
        AddTask(task);
        return task;
    }

    private void AddTask(TaskItem task)
    {
        if (!_tasks.TryAdd(task.Id, task))
        {
            throw new InvalidOperationException($"A task with identifier '{task.Id}' already exists on this board.");
        }
    }

    public void MoveTask(Guid taskId, WorkflowColumn column) => GetTask(taskId).MoveTo(column);

    public void AssignTask(Guid taskId, Guid? accountId) => GetTask(taskId).AssignTo(accountId);

    private TaskItem GetTask(Guid taskId) =>
        _tasks.TryGetValue(taskId, out var task)
            ? task
            : throw new KeyNotFoundException($"Task '{taskId}' was not found on this board.");
}