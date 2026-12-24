using System.Text.Json;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using NervOS.Application.Ports;
using NervOS.Core.Agents;
using NervOS.Core.Writing;

namespace NervOS.Infrastructure.Persistence;

public sealed class WritingStore(string root) : IWritingStore, IConnectedStore, ITemplateStore
{
    private T WithContext<T>(Func<PreferencesContext, T> action)
    {
        try
        {
            using var connection = SqlitePreferences.Connect(Path.Combine(root, "Data", "nervos.db"), SqliteOpenMode.ReadWrite);
            using var db = SqlitePreferences.Context(connection);
            return action(db);
        }
        catch (Exception e) when (e is JsonException or SqliteException or DbUpdateException or IOException or
            InvalidOperationException or FormatException or InvalidCastException or UnauthorizedAccessException)
        {
            throw new StorageException();
        }
    }

    public Connection? Current() => WithContext(db =>
    {
        var row = db.Connections.SingleOrDefault();
        if (row == null) return null;
        return new Connection(row.Revision, new Destination(row.Provider, row.Model), row.Remember);
    });

    public void SetConnection(Connection? connection) => WithContext(db =>
    {
        var old = db.Connections.SingleOrDefault();
        if (connection == null)
        {
            if (old != null) db.Remove(old);
        }
        else
        {
            var row = old ?? new CloudConnection { Id = 1, Model = connection.Target.Model };
            row.Revision = connection.Revision;
            row.Model = connection.Target.Model;
            row.Provider = connection.Target.Provider;
            row.Remember = connection.Remember;
            if (old == null) db.Add(row);
        }
        return db.SaveChanges();
    });

    public bool LocalOnly() => WithContext(db => db.Preferences.Single(p => p.Id == 1).LocalOnly);

    public Limits Limits() => WithContext(db =>
    {
        var json = db.Preferences.Single().LimitsJson;
        if (json == null) return new Limits();
        return JsonSerializer.Deserialize<Limits>(json) is { Valid: true } limits ? limits : throw new StorageException();
    });

    public void SetLimits(Limits value) => WithContext(db =>
    {
        if (!value.Valid) throw new ArgumentException(nameof(value));
        db.Preferences.Single().LimitsJson = JsonSerializer.Serialize(value);
        return db.SaveChanges();
    });

    public List<Usage> Month(DateOnly day) => WithContext(db =>
    {
        var start = day.AddDays(1 - day.Day);
        var end = start.AddMonths(1);
        return db.UsageDays.AsNoTracking().Where(u => u.Day >= start && u.Day < end).ToList();
    });

    public DesktopOptions Options() => WithContext(db => db.Preferences
        .Select(p => new DesktopOptions(p.QuitOnClose, p.MuteNotifications, p.TrayExplained)).Single());

    public void SetOptions(DesktopOptions options) => WithContext(db =>
    {
        var row = db.Preferences.Single();
        row.QuitOnClose = options.QuitOnClose;
        row.MuteNotifications = options.MuteNotifications;
        row.TrayExplained = options.TrayExplained;
        return db.SaveChanges();
    });

    public List<TaskEvent> Events(Guid id) => WithContext(db => db.TaskEvents.Where(e => e.TaskId == id)
        .OrderBy(e => e.Sequence).Select(e => new TaskEvent(DateTime.SpecifyKind(e.AtUtc, DateTimeKind.Utc), e.Stage, e.Failure, e.Attempt)).ToList());

    public void SetLocalOnly(bool enabled) => WithContext(db =>
    {
        db.Preferences.Single(p => p.Id == 1).LocalOnly = enabled;
        return db.SaveChanges();
    });

    public List<AgentProfile> Profiles() => WithContext(db => db.Agents.AsNoTracking().OrderBy(a => a.Name)
        .Select(a => new AgentProfile(a.Id, a.Name, a.Description, a.Instructions,
            new Destination(a.Provider, a.Model, a.Digest), a.Enabled, a.Version,
            DateTime.SpecifyKind(a.CreatedUtc, DateTimeKind.Utc), DateTime.SpecifyKind(a.UpdatedUtc, DateTimeKind.Utc), a.AllowDocuments,
            new AgentOptions(a.Icon, a.Blocked, a.DailyCalls, a.Seconds, a.DailyUsd, a.MonthlyUsd), ReadPackage(a.PackageJson), ReadBackup(a.PreviousJson))).ToList());

    private sealed record BackupData(byte[] Manifest, string Purpose, string Instructions);

    private static PackageBackup? ReadBackup(string? json)
    {
        if (json == null) return null;
        var data = JsonSerializer.Deserialize<BackupData>(json) ?? throw new StorageException();
        if (data.Manifest == null || data.Purpose == null || data.Instructions == null) throw new StorageException();
        try { return new(AgentPackage.Decode(data.Manifest), data.Purpose, data.Instructions); }
        catch (PackageException) { throw new StorageException(); }
    }

    public IReadOnlyList<AgentPackage> Templates() => WithContext(db => db.Templates.AsNoTracking()
        .Select(row => row.Manifest).AsEnumerable().Select(json => ReadPackage(json)!).ToList().AsReadOnly());

    public void AddTemplate(AgentPackage package) => WithContext(db =>
    {
        db.Add(new SavedTemplate { Id = Guid.NewGuid(), Manifest = System.Text.Encoding.UTF8.GetString(package.Encode()) });
        return db.SaveChanges();
    });

    public void RemoveTemplate(AgentPackage package) => WithContext(db =>
    {
        var json = System.Text.Encoding.UTF8.GetString(package.Encode());
        db.Remove(db.Templates.Single(row => row.Manifest == json));
        return db.SaveChanges();
    });

    private static AgentPackage? ReadPackage(string? json)
    {
        if (json == null) return null;
        try { return AgentPackage.Decode(System.Text.Encoding.UTF8.GetBytes(json)); }
        catch (PackageException) { throw new StorageException(); }
    }

    public void SaveProfile(AgentProfile profile) => WithContext(db =>
    {
        var row = new AgentRow
        {
            Id = profile.Id,
            PreviousJson = profile.Previous is { } previous
                ? JsonSerializer.Serialize(new BackupData(previous.Package.Encode(), previous.Purpose, previous.Instructions)) : null,
            PackageJson = profile.Package == null ? null : System.Text.Encoding.UTF8.GetString(profile.Package.Encode()),
            Name = profile.Name,
            Description = profile.Description,
            Instructions = profile.Instructions,
            Provider = profile.Target.Provider,
            Model = profile.Target.Model,
            Digest = profile.Target.Digest,
            Version = profile.Version,
            AllowDocuments = profile.AllowDocuments,
            Icon = profile.Options.Icon,
            Blocked = profile.Options.Blocked,
            DailyCalls = profile.Options.DailyCalls,
            Seconds = profile.Options.Seconds,
            DailyUsd = profile.Options.DailyUsd,
            MonthlyUsd = profile.Options.MonthlyUsd,
            Enabled = profile.Enabled,
            CreatedUtc = profile.CreatedUtc,
            UpdatedUtc = profile.UpdatedUtc
        };
        if (profile.Version == 1) db.Add(row);
        else db.Update(row).Property(a => a.Version).OriginalValue = profile.Version - 1;
        return db.SaveChanges();
    });

    public void RemoveProfile(Guid id, int version) => WithContext(db =>
    {
        db.Remove(db.Agents.Single(a => a.Id == id && a.Version == version));
        return db.SaveChanges();
    });

    public void Begin(Guid id, Guid reviewId, Connection connection, AgentProfile? agent = null, Template template = Template.Writing, StepTag? step = null) => WithContext(db =>
    {
        var task = new WritingTask
        {
            Id = id,
            ReviewId = reviewId,
            RunId = step?.RunId,
            StepNumber = step?.Number,
            StepName = step?.Name,
            QueueOrder = (db.Tasks.Max(t => (long?)t.QueueOrder) ?? 0) + 1,
            Revision = connection.Revision,
            Agent = agent?.Name ?? template.Describe().Name,
            AgentId = agent?.Id,
            BuiltInKey = agent == null ? AgentKeys.For(null, template) : null,
            AgentVersion = agent?.Version ?? 1,
            Digest = connection.Target.Digest,
            Provider = connection.Target.Provider,
            Model = connection.Target.Model,
            UpdatedUtc = DateTime.UtcNow,
            Stage = Stage.Queued
        };
        db.Tasks.Add(task);
        Record(db, task, 1);
        return db.SaveChanges();
    });

    public void BeginConnected(Guid id, Guid review, Guid pairing, Guid externalId, string name, string fingerprint) => WithContext(db =>
    {
        var task = new WritingTask
        {
            Id = id,
            ReviewId = review,
            Revision = pairing,
            ExternalId = externalId,
            Agent = name,
            AgentVersion = 1,
            Digest = fingerprint,
            Provider = Provider.Connected,
            Model = "Text task",
            QueueOrder = (db.Tasks.Max(t => (long?)t.QueueOrder) ?? 0) + 1,
            UpdatedUtc = DateTime.UtcNow,
            Stage = Stage.Queued
        };
        db.Tasks.Add(task);
        Record(db, task, 1);
        TransitionTo(db, task, Stage.Running, Failure.None);
        return db.SaveChanges();
    });

    private static int NextSequence(PreferencesContext db, Guid taskId)
    {
        var saved = db.TaskEvents.Where(e => e.TaskId == taskId).Select(e => (int?)e.Sequence).Max() ?? 0;
        var pending = db.ChangeTracker.Entries<WritingEvent>()
            .Where(e => e.State == EntityState.Added && e.Entity.TaskId == taskId)
            .Select(e => e.Entity.Sequence)
            .DefaultIfEmpty(0)
            .Max();
        return Math.Max(saved, pending) + 1;
    }

    private static void Record(PreferencesContext db, WritingTask task, int attempt = 1) =>
        db.TaskEvents.Add(new WritingEvent
        {
            TaskId = task.Id,
            Sequence = NextSequence(db, task.Id),
            Attempt = attempt,
            Stage = task.Stage,
            Failure = task.Failure,
            AtUtc = task.UpdatedUtc
        });

    private static void TransitionTo(PreferencesContext db, WritingTask task, Stage to, Failure failure)
    {
        if (!Transition.Allows(task.Stage, to)) throw new StorageException();
        task.Stage = to;
        task.Failure = failure;
        task.UpdatedUtc = DateTime.UtcNow;
        Record(db, task);
    }

    internal static void InterruptUnfinished(PreferencesContext db)
    {
        foreach (var task in db.Tasks.Where(t => t.Stage == Stage.Queued || t.Stage == Stage.Running || t.Stage == Stage.Cancelling).ToList())
            TransitionTo(db, task, Stage.Interrupted, task.Stage == Stage.Queued ? Failure.Stale : Failure.Uncertain);
        db.SaveChanges();
    }

    public void Move(Guid id, Stage from, Stage to, Failure failure, string? result, string? sourceName = null, Usage? usage = null) => WithContext(db =>
    {
        var task = db.Tasks.Single(t => t.Id == id && t.Stage == from);
        TransitionTo(db, task, to, failure);
        if (usage != null)
        {
            var row = db.UsageDays.Find(usage.Day, usage.Agent);
            if (row == null) db.UsageDays.Add(usage);
            else db.Entry(row).CurrentValues.SetValues(usage);
            if (to == Stage.Running)
            {
                var start = usage.Day.AddDays(1 - usage.Day.Day);
                db.RemoveRange(db.UsageDays.Where(u => u.Day < start));
            }
        }
        if (to == Stage.Completed)
        {
            if (string.IsNullOrWhiteSpace(result)) throw new StorageException();
            db.Results.Add(new WritingResult { TaskId = id, Text = result, SourceName = sourceName });
        }
        // EF saves the event, conditional task update and optional result in one transaction.
        return db.SaveChanges();
    });

    public List<Entry> History() => WithContext(db => db.Tasks.AsNoTracking().OrderByDescending(t => t.UpdatedUtc)
        .Select(t => new Entry(t.Id, new Destination(t.Provider, t.Model, t.Digest),
            DateTime.SpecifyKind(t.UpdatedUtc, DateTimeKind.Utc), t.Stage, t.Failure, t.Result != null,
            t.AgentId, t.Agent, t.AgentVersion, t.Result == null ? null : t.Result.SourceName, t.QueueOrder, t.RunId, t.StepNumber, t.StepName, t.BuiltInKey, t.ExternalId)).ToList());

    public string? Result(Guid id) => WithContext(db =>
        db.Results.Where(r => r.TaskId == id).Select(r => r.Text).SingleOrDefault());

    public void Delete(Guid id, bool includeHistory) => WithContext(db =>
    {
        var task = db.Tasks.Include(t => t.Result).Single(t => t.Id == id);
        if (task.Stage is Stage.Queued or Stage.Running or Stage.Cancelling) throw new StorageException();
        if (includeHistory) db.Remove(task);
        else if (task.Result != null) db.Remove(task.Result);
        return db.SaveChanges();
    });
}
