namespace EkipGorev.Api.Domain;

/// <summary>
/// Görev ve görevle ilgili bütün iş kuralları.
/// Alt görev kurallarının doğru çalışması için <see cref="SubTasks"/> yüklenmiş olmalıdır.
/// </summary>
public class TaskItem
{
    public const int MaxInProgressPerUser = 3;

    public int Id { get; set; }
    public required string Title { get; set; }
    public int AssigneeId { get; set; }
    public TaskPriority Priority { get; set; }
    public DateOnly DueDate { get; set; }
    public TaskState Status { get; set; } = TaskState.ToDo;
    public DateTime CreatedAt { get; set; }
    public DateTime? StartedAt { get; set; }
    public DateTime? CompletedAt { get; set; }
    public List<SubTask> SubTasks { get; set; } = [];
    public List<StatusChange> StatusChanges { get; set; } = [];

    /// <param name="next">İstenen yeni durum.</param>
    /// <param name="actor">İsteği yapan kullanıcı.</param>
    /// <param name="assigneeInProgressCount">Atanan kişinin şu an In Progress olan görev sayısı.</param>
    /// <param name="now">Değişiklik zamanı (UTC).</param>
    public void ChangeStatus(TaskState next, User actor, int assigneeInProgressCount, DateTime now)
    {
        // Kural 4: yalnızca atanan kişi veya yönetici.
        if (actor.Role != UserRole.Manager && actor.Id != AssigneeId)
        {
            throw new DomainException(ErrorKind.Forbidden, "status_change_forbidden",
                "Durumu yalnızca görevin atandığı kişi veya bir yönetici değiştirebilir.");
        }

        // Kural 1: yalnızca bir adım ileri.
        if ((int)next != (int)Status + 1)
        {
            throw new DomainException(ErrorKind.Conflict, "invalid_status_transition",
                $"{Status} durumundan {next} durumuna geçilemez. Sıra: ToDo, InProgress, Done.");
        }

        // Kural 2: açık alt görev varken tamamlanamaz.
        if (next == TaskState.Done && SubTasks.Any(s => !s.IsCompleted))
        {
            throw new DomainException(ErrorKind.Conflict, "incomplete_subtasks",
                "Tamamlanmamış alt görevi olan görev Done yapılamaz.");
        }

        if (next == TaskState.InProgress)
        {
            EnsureCapacity(assigneeInProgressCount);
            StartedAt = now;
        }
        else
        {
            CompletedAt = now;
        }

        // Kural 5: her değişiklik kaydedilir.
        StatusChanges.Add(new StatusChange
        {
            TaskItemId = Id,
            ChangedById = actor.Id,
            FromStatus = Status,
            ToStatus = next,
            ChangedAt = now
        });
        Status = next;
    }

    /// <param name="newAssigneeId">Yeni atanan kişi.</param>
    /// <param name="newAssigneeInProgressCount">Yeni kişinin şu an In Progress olan görev sayısı.</param>
    public void Reassign(int newAssigneeId, int newAssigneeInProgressCount)
    {
        if (newAssigneeId == AssigneeId)
        {
            return;
        }

        // Kural 3: sınır, atanan kişi değiştirilerek aşılamaz.
        if (Status == TaskState.InProgress)
        {
            EnsureCapacity(newAssigneeInProgressCount);
        }

        AssigneeId = newAssigneeId;
    }

    public SubTask AddSubTask(string title)
    {
        // Aksi halde Done bir görevin açık alt görevi olabilirdi (kural 2).
        if (Status == TaskState.Done)
        {
            throw new DomainException(ErrorKind.Conflict, "task_already_done",
                "Done durumundaki göreve alt görev eklenemez.");
        }

        var subTask = new SubTask { TaskItemId = Id, Title = title };
        SubTasks.Add(subTask);
        return subTask;
    }

    public SubTask CompleteSubTask(int subTaskId)
    {
        var subTask = SubTasks.SingleOrDefault(s => s.Id == subTaskId)
            ?? throw new DomainException(ErrorKind.NotFound, "subtask_not_found", "Alt görev bulunamadı.");

        subTask.IsCompleted = true;
        return subTask;
    }

    private static void EnsureCapacity(int inProgressCount)
    {
        if (inProgressCount >= MaxInProgressPerUser)
        {
            throw new DomainException(ErrorKind.Conflict, "in_progress_limit",
                $"Bir kullanıcının aynı anda en fazla {MaxInProgressPerUser} görevi In Progress olabilir.");
        }
    }
}
