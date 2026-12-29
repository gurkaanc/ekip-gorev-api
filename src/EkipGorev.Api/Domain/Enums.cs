namespace EkipGorev.Api.Domain;

public enum UserRole
{
    Manager,
    Member
}

// Sıra önemli: durum yalnızca bir sonraki değere ilerleyebilir.
public enum TaskState
{
    ToDo = 0,
    InProgress = 1,
    Done = 2
}

public enum TaskPriority
{
    Low,
    Medium,
    High
}
