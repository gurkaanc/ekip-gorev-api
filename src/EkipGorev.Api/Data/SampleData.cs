using System.Diagnostics;
using EkipGorev.Api.Domain;
using EkipGorev.Api.Services;

namespace EkipGorev.Api.Data;

/// <summary>Raporu büyük veriyle denemek için örnek görev üretir ve sorgu süresini ölçer.</summary>
public static class SampleData
{
    public static async Task SeedAndMeasureAsync(IServiceProvider services, int count)
    {
        var db = services.GetRequiredService<AppDbContext>();
        var random = new Random(42); // Sabit tohum: her çalıştırmada aynı dağılım.
        var now = DateTime.UtcNow;

        for (var i = 1; i <= count; i++)
        {
            db.Tasks.Add(CreateTask(random, now, i));
        }

        await db.SaveChangesAsync();
        Console.WriteLine($"{count} görev eklendi.");

        var reports = services.GetRequiredService<ReportService>();
        await reports.GetWorkloadAsync(default); // Isınma: ilk çağrı derleme süresini de içerir.

        var durations = new List<double>();
        for (var i = 0; i < 20; i++)
        {
            var watch = Stopwatch.StartNew();
            await reports.GetWorkloadAsync(default);
            durations.Add(watch.Elapsed.TotalMilliseconds);
        }

        durations.Sort();
        Console.WriteLine($"Rapor süresi (20 ölçümün ortancası): {durations[10]:F1} ms");
    }

    // 3 aktif görev sınırı burada bilerek uygulanmaz (vaka çalışması 2.4).
    private static TaskItem CreateTask(Random random, DateTime now, int number)
    {
        var assigneeId = random.Next(1, 5);
        var status = (TaskState)random.Next(0, 3);
        var startedAt = now.AddDays(-random.Next(1, 90));

        var task = new TaskItem
        {
            Title = $"Örnek görev {number}",
            AssigneeId = assigneeId,
            Priority = (TaskPriority)random.Next(0, 3),
            DueDate = DateOnly.FromDateTime(now.AddDays(random.Next(-60, 60))),
            Status = status,
            CreatedAt = startedAt.AddDays(-1)
        };

        if (status != TaskState.ToDo)
        {
            task.StartedAt = startedAt;
            task.StatusChanges.Add(Change(assigneeId, TaskState.ToDo, TaskState.InProgress, startedAt));
        }

        if (status == TaskState.Done)
        {
            var completedAt = startedAt.AddHours(random.Next(1, 24));
            task.CompletedAt = completedAt;
            task.StatusChanges.Add(Change(assigneeId, TaskState.InProgress, TaskState.Done, completedAt));
        }

        return task;
    }

    private static StatusChange Change(int userId, TaskState from, TaskState to, DateTime at) =>
        new() { ChangedById = userId, FromStatus = from, ToStatus = to, ChangedAt = at };
}
