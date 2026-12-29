namespace EkipGorev.Api.Domain;

public class User
{
    public int Id { get; set; }
    public required string Username { get; set; }
    public UserRole Role { get; set; }
}

public class SubTask
{
    public int Id { get; set; }
    public int TaskItemId { get; set; }
    public required string Title { get; set; }
    public bool IsCompleted { get; set; }
}

/// <summary>Bir durum değişikliğinin kaydı: kim, ne zaman, nereden nereye.</summary>
public class StatusChange
{
    public int Id { get; set; }
    public int TaskItemId { get; set; }
    public int ChangedById { get; set; }
    public TaskState FromStatus { get; set; }
    public TaskState ToStatus { get; set; }
    public DateTime ChangedAt { get; set; }
}
