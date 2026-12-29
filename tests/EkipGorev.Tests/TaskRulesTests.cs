using EkipGorev.Api.Domain;
using Xunit;

namespace EkipGorev.Tests;

/// <summary>Kurallar veritabanı ve HTTP olmadan, doğrudan domain sınıfı üzerinde denenir.</summary>
public class TaskRulesTests
{
    private static readonly DateTime Now = new(2027, 1, 15, 12, 0, 0, DateTimeKind.Utc);
    private static readonly User Ayse = new() { Id = 1, Username = "Ayşe", Role = UserRole.Manager };
    private static readonly User Mehmet = new() { Id = 2, Username = "Mehmet", Role = UserRole.Member };
    private static readonly User Zeynep = new() { Id = 3, Username = "Zeynep", Role = UserRole.Member };

    private static TaskItem MehmetsTask(TaskState status = TaskState.ToDo) =>
        new() { Id = 10, Title = "Deneme", AssigneeId = Mehmet.Id, Status = status };

    [Theory]
    [InlineData(TaskState.ToDo, TaskState.Done)]
    [InlineData(TaskState.InProgress, TaskState.ToDo)]
    [InlineData(TaskState.Done, TaskState.InProgress)]
    [InlineData(TaskState.ToDo, TaskState.ToDo)]
    public void Status_cannot_skip_or_go_back(TaskState from, TaskState to)
    {
        var task = MehmetsTask(from);

        var error = Assert.Throws<DomainException>(() => task.ChangeStatus(to, Mehmet, 0, Now));

        Assert.Equal("invalid_status_transition", error.Code);
        Assert.Equal(from, task.Status);
    }

    [Fact]
    public void Status_change_is_recorded()
    {
        var task = MehmetsTask();

        task.ChangeStatus(TaskState.InProgress, Ayse, 0, Now);

        var change = Assert.Single(task.StatusChanges);
        Assert.Equal(Ayse.Id, change.ChangedById);
        Assert.Equal(TaskState.ToDo, change.FromStatus);
        Assert.Equal(TaskState.InProgress, change.ToStatus);
        Assert.Equal(Now, change.ChangedAt);
        Assert.Equal(Now, task.StartedAt);
    }

    [Fact]
    public void Task_with_open_subtask_cannot_be_done()
    {
        var task = MehmetsTask(TaskState.InProgress);
        task.SubTasks.Add(new SubTask { Id = 1, Title = "a", IsCompleted = true });
        task.SubTasks.Add(new SubTask { Id = 2, Title = "b", IsCompleted = true });
        task.SubTasks.Add(new SubTask { Id = 3, Title = "c" });

        var error = Assert.Throws<DomainException>(() => task.ChangeStatus(TaskState.Done, Mehmet, 1, Now));
        Assert.Equal("incomplete_subtasks", error.Code);

        task.CompleteSubTask(3);
        task.ChangeStatus(TaskState.Done, Mehmet, 1, Now);
        Assert.Equal(TaskState.Done, task.Status);
    }

    [Fact]
    public void Fourth_task_cannot_be_started_even_by_manager()
    {
        var task = MehmetsTask();

        var error = Assert.Throws<DomainException>(() => task.ChangeStatus(TaskState.InProgress, Ayse, 3, Now));

        Assert.Equal("in_progress_limit", error.Code);
    }

    [Fact]
    public void Limit_cannot_be_bypassed_by_reassigning()
    {
        var task = MehmetsTask(TaskState.InProgress);

        var error = Assert.Throws<DomainException>(() => task.Reassign(Zeynep.Id, 3));

        Assert.Equal("in_progress_limit", error.Code);
        Assert.Equal(Mehmet.Id, task.AssigneeId);
    }

    [Fact]
    public void Other_member_cannot_change_status()
    {
        var task = MehmetsTask();

        var error = Assert.Throws<DomainException>(() => task.ChangeStatus(TaskState.InProgress, Zeynep, 0, Now));

        Assert.Equal(ErrorKind.Forbidden, error.Kind);
    }

    [Fact]
    public void Subtask_cannot_be_added_to_done_task()
    {
        var task = MehmetsTask(TaskState.Done);

        var error = Assert.Throws<DomainException>(() => task.AddSubTask("geç kalan"));

        Assert.Equal("task_already_done", error.Code);
    }
}
