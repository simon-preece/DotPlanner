using DotPlanner.Domain.Entities;
using DotPlanner.Domain.Enums;

namespace DotPlanner.Domain.Tests;

public sealed class BoardTests
{
    [Fact]
    public void NewTasksUseFixedColumnsAndCanBeAssignedAndMoved()
    {
        var board = new Board();
        var assigneeId = Guid.NewGuid();
        var task = board.CreateTask(Guid.NewGuid(), "  Ship release  ", "  Validate build  ");

        Assert.Equal([WorkflowColumn.Backlog, WorkflowColumn.InProgress, WorkflowColumn.Done], Board.Columns);
        Assert.Equal("Ship release", task.Title);
        Assert.Equal("Validate build", task.Description);
        Assert.Equal(WorkflowColumn.Backlog, task.Column);

        board.AssignTask(task.Id, assigneeId);
        board.MoveTask(task.Id, WorkflowColumn.InProgress);

        Assert.Equal(assigneeId, task.AssigneeAccountId);
        Assert.Equal(WorkflowColumn.InProgress, task.Column);
    }

    [Fact]
    public void EmptyTaskTitleIsRejected()
    {
        var board = new Board();

        Assert.Throws<ArgumentException>(() => board.CreateTask(Guid.NewGuid(), " "));
    }
}