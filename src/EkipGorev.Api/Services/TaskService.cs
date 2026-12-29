using EkipGorev.Api.Contracts;
using EkipGorev.Api.Data;
using EkipGorev.Api.Domain;
using Microsoft.EntityFrameworkCore;

namespace EkipGorev.Api.Services;

/// <summary>
/// Veriyi yükler, kuralı <see cref="TaskItem"/> üzerinde çalıştırır ve kaydeder.
/// Değiştiren her işlem bir transaction içindedir: SQLite aynı anda tek yazma
/// transaction'ına izin verdiği için "say, kontrol et, kaydet" adımları araya başka istek
/// girmeden tamamlanır.
/// </summary>
public class TaskService(AppDbContext db, TimeProvider clock)
{
    public async Task<PagedResponse<TaskListItem>> ListAsync(
        TaskState? status, int? assigneeId, int page, int pageSize, CancellationToken ct)
    {
        var query = db.Tasks.AsNoTracking();

        if (status is not null)
        {
            query = query.Where(t => t.Status == status);
        }

        if (assigneeId is not null)
        {
            query = query.Where(t => t.AssigneeId == assigneeId);
        }

        var totalCount = await query.CountAsync(ct);
        var items = await query
            .OrderBy(t => t.Id)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(TaskListItem.Projection)
            .ToListAsync(ct);

        return new PagedResponse<TaskListItem>(items, page, pageSize, totalCount);
    }

    public async Task<TaskResponse> GetAsync(int id, CancellationToken ct) =>
        TaskResponse.From(await FindAsync(id, ct));

    public Task<TaskResponse> CreateAsync(SaveTaskRequest request, CancellationToken ct) =>
        InTransactionAsync(async () =>
        {
            await EnsureUserExistsAsync(request.AssigneeId!.Value, ct);

            var task = new TaskItem
            {
                Title = request.Title!.Trim(),
                AssigneeId = request.AssigneeId.Value,
                Priority = request.Priority!.Value,
                DueDate = request.DueDate!.Value,
                CreatedAt = Now()
            };
            db.Tasks.Add(task);
            await db.SaveChangesAsync(ct);
            return TaskResponse.From(task);
        }, ct);

    public Task<TaskResponse> UpdateAsync(int id, SaveTaskRequest request, CancellationToken ct) =>
        InTransactionAsync(async () =>
        {
            var task = await FindAsync(id, ct);
            var assigneeId = request.AssigneeId!.Value;
            await EnsureUserExistsAsync(assigneeId, ct);

            task.Reassign(assigneeId, await CountInProgressAsync(assigneeId, ct));
            task.Title = request.Title!.Trim();
            task.Priority = request.Priority!.Value;
            task.DueDate = request.DueDate!.Value;

            await db.SaveChangesAsync(ct);
            return TaskResponse.From(task);
        }, ct);

    public Task DeleteAsync(int id, CancellationToken ct) =>
        InTransactionAsync(async () =>
        {
            // Alt görevler ve durum geçmişi veritabanında cascade ile silinir.
            db.Tasks.Remove(await FindAsync(id, ct));
            await db.SaveChangesAsync(ct);
            return true;
        }, ct);

    public Task<TaskResponse> ChangeStatusAsync(int id, TaskState next, User actor, CancellationToken ct) =>
        InTransactionAsync(async () =>
        {
            var task = await FindAsync(id, ct);
            task.ChangeStatus(next, actor, await CountInProgressAsync(task.AssigneeId, ct), Now());

            await db.SaveChangesAsync(ct);
            return TaskResponse.From(task);
        }, ct);

    public Task<SubTaskResponse> AddSubTaskAsync(int taskId, string title, CancellationToken ct) =>
        InTransactionAsync(async () =>
        {
            var task = await FindAsync(taskId, ct);
            var subTask = task.AddSubTask(title.Trim());

            await db.SaveChangesAsync(ct);
            return SubTaskResponse.From(subTask);
        }, ct);

    public Task<SubTaskResponse> CompleteSubTaskAsync(int taskId, int subTaskId, CancellationToken ct) =>
        InTransactionAsync(async () =>
        {
            var task = await FindAsync(taskId, ct);
            var subTask = task.CompleteSubTask(subTaskId);

            await db.SaveChangesAsync(ct);
            return SubTaskResponse.From(subTask);
        }, ct);

    public async Task<List<StatusChangeResponse>> GetHistoryAsync(int taskId, CancellationToken ct)
    {
        if (!await db.Tasks.AnyAsync(t => t.Id == taskId, ct))
        {
            throw TaskNotFound();
        }

        return await db.StatusChanges
            .AsNoTracking()
            .Where(c => c.TaskItemId == taskId)
            .OrderBy(c => c.Id)
            .Join(db.Users, c => c.ChangedById, u => u.Id, (c, u) =>
                new StatusChangeResponse(u.Id, u.Username, c.FromStatus, c.ToStatus, c.ChangedAt))
            .ToListAsync(ct);
    }

    private async Task<TaskItem> FindAsync(int id, CancellationToken ct) =>
        await db.Tasks.Include(t => t.SubTasks).SingleOrDefaultAsync(t => t.Id == id, ct)
        ?? throw TaskNotFound();

    private Task<int> CountInProgressAsync(int userId, CancellationToken ct) =>
        db.Tasks.CountAsync(t => t.AssigneeId == userId && t.Status == TaskState.InProgress, ct);

    private async Task EnsureUserExistsAsync(int userId, CancellationToken ct)
    {
        if (!await db.Users.AnyAsync(u => u.Id == userId, ct))
        {
            throw new DomainException(ErrorKind.Invalid, "assignee_not_found", "Atanan kullanıcı bulunamadı.");
        }
    }

    private async Task<T> InTransactionAsync<T>(Func<Task<T>> action, CancellationToken ct)
    {
        // Microsoft.Data.Sqlite bu çağrıda BEGIN IMMEDIATE çalıştırır: yazma kilidi en baştan alınır.
        // Hata fırlarsa commit edilmez ve transaction kendiliğinden geri alınır.
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        var result = await action();
        await transaction.CommitAsync(ct);
        return result;
    }

    private DateTime Now() => clock.GetUtcNow().UtcDateTime;

    private static DomainException TaskNotFound() =>
        new(ErrorKind.NotFound, "task_not_found", "Görev bulunamadı.");
}
