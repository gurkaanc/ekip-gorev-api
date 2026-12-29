using System.ComponentModel.DataAnnotations;
using System.Linq.Expressions;
using System.Text.Json.Serialization;
using EkipGorev.Api.Domain;

namespace EkipGorev.Api.Contracts;

// Güncelleme de aynı alanları alır. "status" burada bilerek yok: durum ayrı adresten değişir.
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public record SaveTaskRequest(
    [Required, StringLength(200)] string? Title,
    [Required] int? AssigneeId,
    [Required] TaskPriority? Priority,
    [Required] DateOnly? DueDate);

public record ChangeStatusRequest([Required] TaskState? Status);

public record CreateSubTaskRequest([Required, StringLength(200)] string? Title);

public record SubTaskResponse(int Id, string Title, bool IsCompleted)
{
    public static SubTaskResponse From(SubTask s) => new(s.Id, s.Title, s.IsCompleted);
}

public record TaskResponse(
    int Id,
    string Title,
    int AssigneeId,
    TaskPriority Priority,
    DateOnly DueDate,
    TaskState Status,
    DateTime CreatedAt,
    DateTime? StartedAt,
    DateTime? CompletedAt,
    IReadOnlyList<SubTaskResponse> SubTasks)
{
    public static TaskResponse From(TaskItem t) => new(
        t.Id, t.Title, t.AssigneeId, t.Priority, t.DueDate, t.Status,
        t.CreatedAt, t.StartedAt, t.CompletedAt,
        t.SubTasks.OrderBy(s => s.Id).Select(SubTaskResponse.From).ToList());
}

/// <summary>Listede alt görevler dönmez; ayrıntı için tekil görev adresi kullanılır.</summary>
public record TaskListItem(
    int Id,
    string Title,
    int AssigneeId,
    TaskPriority Priority,
    DateOnly DueDate,
    TaskState Status)
{
    public static readonly Expression<Func<TaskItem, TaskListItem>> Projection =
        t => new TaskListItem(t.Id, t.Title, t.AssigneeId, t.Priority, t.DueDate, t.Status);
}

public record PagedResponse<T>(IReadOnlyList<T> Items, int Page, int PageSize, int TotalCount);

public record StatusChangeResponse(
    int ChangedById,
    string ChangedBy,
    TaskState FromStatus,
    TaskState ToStatus,
    DateTime ChangedAt);

public record UserResponse(int Id, string Username, UserRole Role);
