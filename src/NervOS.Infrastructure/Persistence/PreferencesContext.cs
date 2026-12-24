using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;
using NervOS.Core.Settings;
using NervOS.Core.Writing;

namespace NervOS.Infrastructure.Persistence;

internal sealed class PreferencesContext(DbContextOptions<PreferencesContext> options) : DbContext(options)
{
    public DbSet<Usage> UsageDays => Set<Usage>();
    public DbSet<Preference> Preferences => Set<Preference>();
    public DbSet<CloudConnection> Connections => Set<CloudConnection>();
    public DbSet<WritingTask> Tasks => Set<WritingTask>();
    public DbSet<WritingEvent> TaskEvents => Set<WritingEvent>();
    public DbSet<WritingResult> Results => Set<WritingResult>();
    public DbSet<SavedTemplate> Templates => Set<SavedTemplate>();
    public DbSet<AgentRow> Agents => Set<AgentRow>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Usage>().HasKey(u => new { u.Day, u.Agent });
        var row = modelBuilder.Entity<Preference>();
        row.Property(p => p.Id).ValueGeneratedNever();
        row.Property(p => p.Theme).HasConversion<string>();
        row.HasData(new Preference { Id = 1, Theme = Theme.Light });

        modelBuilder.Entity<CloudConnection>().Property(c => c.Id).ValueGeneratedNever();
        var task = modelBuilder.Entity<WritingTask>();
        modelBuilder.Entity<AgentRow>().Property(a => a.Version).IsConcurrencyToken();
        modelBuilder.Entity<AgentRow>().HasIndex(a => a.Name).IsUnique();
        task.Property(t => t.AgentVersion).HasDefaultValue(1);
        task.HasIndex(t => new { t.AgentId, t.UpdatedUtc });
        task.HasIndex(t => t.ReviewId).IsUnique();
        task.HasIndex(t => t.UpdatedUtc);
        task.HasIndex(t => new { t.Stage, t.QueueOrder });
        task.Property(t => t.Stage).IsConcurrencyToken();
        modelBuilder.Entity<WritingResult>().HasKey(r => r.TaskId);
        task.HasOne(t => t.Result).WithOne().HasForeignKey<WritingResult>(r => r.TaskId);
        modelBuilder.Entity<WritingEvent>().HasKey(e => new { e.TaskId, e.Sequence });
        modelBuilder.Entity<WritingEvent>().Property(e => e.Attempt).HasDefaultValue(1);
        task.HasMany<WritingEvent>().WithOne().HasForeignKey(e => e.TaskId);
    }
}

internal sealed class Preference
{
    public int Id { get; set; }
    public string? LimitsJson { get; set; }
    public Theme Theme { get; set; }
    public bool LocalOnly { get; set; }
    public bool QuitOnClose { get; set; }
    public bool MuteNotifications { get; set; }
    public bool TrayExplained { get; set; }
}

internal sealed class DesignFactory : IDesignTimeDbContextFactory<PreferencesContext>
{
    public PreferencesContext CreateDbContext(string[] args) =>
        new(new DbContextOptionsBuilder<PreferencesContext>().UseSqlite("Data Source=:memory:").Options);
}
