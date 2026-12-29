using EkipGorev.Api.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace EkipGorev.Api.Data;

public class AppDbContext(DbContextOptions<AppDbContext> options) : DbContext(options)
{
    public DbSet<User> Users => Set<User>();
    public DbSet<TaskItem> Tasks => Set<TaskItem>();
    public DbSet<StatusChange> StatusChanges => Set<StatusChange>();

    protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder)
    {
        configurationBuilder.Properties<DateTime>().HaveConversion<UtcDateTimeConverter>();
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<User>().HasData(
            new User { Id = 1, Username = "Ayşe", Role = UserRole.Manager },
            new User { Id = 2, Username = "Mehmet", Role = UserRole.Member },
            new User { Id = 3, Username = "Zeynep", Role = UserRole.Member },
            new User { Id = 4, Username = "Can", Role = UserRole.Member });

        modelBuilder.Entity<TaskItem>(task =>
        {
            task.ToTable("Tasks");
            task.Property(t => t.Title).HasMaxLength(200);
            task.HasOne<User>().WithMany().HasForeignKey(t => t.AssigneeId).OnDelete(DeleteBehavior.Restrict);
            task.HasMany(t => t.SubTasks).WithOne().HasForeignKey(s => s.TaskItemId);
            task.HasMany(t => t.StatusChanges).WithOne().HasForeignKey(c => c.TaskItemId);

            // İş yükü raporu, liste filtresi ve In Progress sayımı bu indeksi kullanır.
            task.HasIndex(t => new { t.AssigneeId, t.Status, t.DueDate, t.StartedAt, t.CompletedAt });
            // Yalnızca duruma göre filtreleme için.
            task.HasIndex(t => t.Status);
        });

        modelBuilder.Entity<SubTask>().Property(s => s.Title).HasMaxLength(200);

        modelBuilder.Entity<StatusChange>()
            .HasOne<User>().WithMany().HasForeignKey(c => c.ChangedById).OnDelete(DeleteBehavior.Restrict);
    }

    // SQLite saat dilimi saklamaz; okunan her tarihin UTC olduğunu belirtiyoruz.
    private sealed class UtcDateTimeConverter() : ValueConverter<DateTime, DateTime>(
        value => value,
        value => DateTime.SpecifyKind(value, DateTimeKind.Utc));
}
