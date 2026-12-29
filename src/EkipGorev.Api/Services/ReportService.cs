using EkipGorev.Api.Data;
using EkipGorev.Api.Domain;
using Microsoft.EntityFrameworkCore;

namespace EkipGorev.Api.Services;

public class WorkloadRow
{
    public int UserId { get; set; }
    public string Username { get; set; } = "";
    public int OpenTaskCount { get; set; }
    public int OverdueTaskCount { get; set; }
    public double? AverageCompletionHours { get; set; }
}

public class ReportService(AppDbContext db, TimeProvider clock)
{
    public Task<List<WorkloadRow>> GetWorkloadAsync(CancellationToken ct)
    {
        var now = clock.GetUtcNow().UtcDateTime;
        var today = DateOnly.FromDateTime(now);
        var since = now.AddDays(-30);
        const int toDo = (int)TaskState.ToDo;
        const int inProgress = (int)TaskState.InProgress;
        const int done = (int)TaskState.Done;

        // Tek sorgu: görevler belleğe çekilmez, hesap veritabanında yapılır.
        // LEFT JOIN sayesinde hiç görevi olmayan kullanıcı da satır olarak gelir.
        // {...} değerleri SQL'e metin olarak değil, parametre olarak gider.
        return db.Database.SqlQuery<WorkloadRow>($"""
            SELECT u.Id AS UserId,
                   u.Username AS Username,
                   SUM(CASE WHEN t.Status IN ({toDo}, {inProgress}) THEN 1 ELSE 0 END) AS OpenTaskCount,
                   SUM(CASE WHEN t.Status <> {done} AND t.DueDate < {today} THEN 1 ELSE 0 END) AS OverdueTaskCount,
                   AVG(CASE WHEN t.Status = {done} AND t.CompletedAt >= {since}
                            THEN (julianday(t.CompletedAt) - julianday(t.StartedAt)) * 24 END) AS AverageCompletionHours
            FROM Users AS u
            LEFT JOIN Tasks AS t ON t.AssigneeId = u.Id
            GROUP BY u.Id, u.Username
            ORDER BY u.Id
            """).ToListAsync(ct);
    }
}
