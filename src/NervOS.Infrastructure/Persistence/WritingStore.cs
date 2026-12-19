using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using NervOS.Application.Ports;
using NervOS.Core.Agents;
using NervOS.Core.Writing;

namespace NervOS.Infrastructure.Persistence;

public sealed class WritingStore(string root) : IWritingStore
{
    private T WithContext<T>(Func<PreferencesContext, T> action)
    {
        try
        {
            using var connection = SqlitePreferences.Connect(Path.Combine(root, "Data", "nervos.db"), SqliteOpenMode.ReadWrite);
            using var db = SqlitePreferences.Context(connection);
            return action(db);
        }
        catch (Exception e) when (e is SqliteException or DbUpdateException or IOException or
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
        .OrderBy(e => e.Sequence).Select(e => new TaskEvent(DateTime.SpecifyKind(e.AtUtc, DateTimeKind.Utc), e.Stage, e.Failure)).ToList());

    public void SetLocalOnly(bool enabled) => WithContext(db =>
    {
        db.Preferences.Single(p => p.Id == 1).LocalOnly = enabled;
        return db.SaveChanges();
    });

    public List<AgentProfile> Profiles() => WithContext(db => db.Agents.AsNoTracking().OrderBy(a => a.Name)
        .Select(a => new AgentProfile(a.Id, a.Name, a.Description, a.Instructions,
            new Destination(a.Provider, a.Model, a.Digest), a.Enabled, a.Version,
            DateTime.SpecifyKind(a.CreatedUtc, DateTimeKind.Utc), DateTime.SpecifyKind(a.UpdatedUtc, DateTimeKind.Utc), a.AllowDocuments)).ToList());

    public void SaveProfile(AgentProfile profile) => WithContext(db =>
    {
        var row = new AgentRow
        {
            Id = profile.Id,
            Name = profile.Name,
            Description = profile.Description,
            Instructions = profile.Instructions,
            Provider = profile.Target.Provider,
            Model = profile.Target.Model,
            Digest = profile.Target.Digest,
            Version = profile.Version,
            AllowDocuments = profile.AllowDocuments,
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

    public void Begin(Guid id, Guid reviewId, Connection connection, AgentProfile? agent = null, Template template = Template.Writing) => WithContext(db =>
    {
        var task = new WritingTask
        {
            Id = id,
            ReviewId = reviewId,
            QueueOrder = (db.Tasks.Max(t => (long?)t.QueueOrder) ?? 0) + 1,
            Revision = connection.Revision,
            Agent = agent?.Name ?? template.Describe().Name,
            AgentId = agent?.Id,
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

    private static void Record(PreferencesContext db, WritingTask task, int sequence) =>
        db.TaskEvents.Add(new WritingEvent
        {
            TaskId = task.Id,
            Sequence = sequence,
            Stage = task.Stage,
            Failure = task.Failure,
            AtUtc = task.UpdatedUtc
        });

    private static void TransitionTo(PreferencesContext db, WritingTask task, Stage to, Failure failure)
    {
        if (!Transition.Allows(task.Stage, to)) throw new StorageException();
        var sequence = task.Stage switch { Stage.Queued => 2, Stage.Running => 3, _ => 4 };
        task.Stage = to;
        task.Failure = failure;
        task.UpdatedUtc = DateTime.UtcNow;
        Record(db, task, sequence);
    }

    internal static void InterruptUnfinished(PreferencesContext db)
    {
        foreach (var task in db.Tasks.Where(t => t.Stage == Stage.Queued || t.Stage == Stage.Running || t.Stage == Stage.Cancelling).ToList())
            TransitionTo(db, task, Stage.Interrupted, task.Stage == Stage.Queued ? Failure.Stale : Failure.Uncertain);
        db.SaveChanges();
    }

    public void Move(Guid id, Stage from, Stage to, Failure failure, string? result, string? sourceName = null) => WithContext(db =>
    {
        var task = db.Tasks.Single(t => t.Id == id && t.Stage == from);
        TransitionTo(db, task, to, failure);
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
            t.AgentId, t.Agent, t.AgentVersion, t.Result == null ? null : t.Result.SourceName, t.QueueOrder)).ToList());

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
