using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using NervOS.Application.Ports;
using NervOS.Application.Settings;
using NervOS.Core.Settings;
using NervOS.Core.Writing;
using NervOS.Infrastructure.Persistence;
using Xunit;

namespace NervOS.IntegrationTests;

public sealed class PreferencesTests : IDisposable
{
    private readonly string root = Directory.CreateTempSubdirectory("NervOS-").FullName;
    private string Database => Path.Combine(root, "Data", "nervos.db");

    private static object? Query(string path, string sql)
    {
        var builder = new SqliteConnectionStringBuilder { DataSource = path, Pooling = false };
        using var db = new SqliteConnection(builder.ToString());
        db.Open();
        using var command = db.CreateCommand();
        command.CommandText = sql;
        return command.ExecuteScalar();
    }

    [Fact]
    public async Task FreshPreferencesArePersistedAndInvalidChangesAreRejected()
    {
        var appearance = new Appearance(new SqlitePreferences(root));
        Assert.Equal(Theme.Light, await appearance.LoadAsync());
        await appearance.SaveAsync(Theme.Dark);
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => appearance.SaveAsync((Theme)99));
        Assert.Equal(Theme.Dark, new SqlitePreferences(root).Open());
        Assert.Equal(13L, Query(Database, "SELECT count(*) FROM __EFMigrationsHistory"));
    }

    [Fact]
    public void TaskEventAttemptMigrationPreservesExistingHistory()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(Database)!);
        using (var db = SqlitePreferences.Connect(Database, SqliteOpenMode.ReadWriteCreate))
        using (var context = SqlitePreferences.Context(db))
            context.Database.Migrate("20261222144605_TemplateLibrary");

        Query(Database, """
            INSERT INTO Tasks (Id,ReviewId,Revision,Agent,AgentVersion,Provider,Model,Stage,Failure,UpdatedUtc)
            VALUES ('11111111-1111-1111-1111-111111111111','22222222-2222-2222-2222-222222222222',
                    '33333333-3333-3333-3333-333333333333','Study Buddy',1,0,'gpt-5.4-mini',2,0,'2026-12-19 10:00:00');
            INSERT INTO TaskEvents (TaskId,Sequence,AtUtc,Stage,Failure) VALUES
                ('11111111-1111-1111-1111-111111111111',1,'2026-12-19 10:00:00',0,0),
                ('11111111-1111-1111-1111-111111111111',2,'2026-12-19 10:00:01',1,0),
                ('11111111-1111-1111-1111-111111111111',3,'2026-12-19 10:00:02',2,0);
            INSERT INTO Results (TaskId,Text) VALUES ('11111111-1111-1111-1111-111111111111','Existing result');
            """);

        new SqlitePreferences(root).Open();
        var store = new WritingStore(root);
        var id = Guid.Parse("11111111-1111-1111-1111-111111111111");
        var events = store.Events(id);
        Assert.Equal([Stage.Queued, Stage.Running, Stage.Completed], events.Select(e => e.Stage));
        Assert.All(events, e => Assert.Equal(1, e.Attempt));
        Assert.Equal("Existing result", store.Result(id));
        Assert.Equal(3L, Query(Path.Combine(root, "Backups", "pre-upgrade.db"), "SELECT count(*) FROM TaskEvents"));
        Assert.Equal(12L, Query(Path.Combine(root, "Backups", "pre-upgrade.db"), "SELECT count(*) FROM __EFMigrationsHistory"));
    }

    [Fact]
    public void CatalogMigrationPreservesOriginalDefinitionAndOverrides()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(Database)!);
        using (var db = SqlitePreferences.Connect(Database, SqliteOpenMode.ReadWriteCreate))
        using (var context = SqlitePreferences.Context(db))
            context.Database.Migrate("20261222065114_AgentPackages");
        var manifest = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "../../../../../samples/reading-notes.nervos"));
        using (var db = SqlitePreferences.Connect(Database, SqliteOpenMode.ReadWrite))
        using (var command = db.CreateCommand())
        {
            command.CommandText = """
                INSERT INTO Agents (Id,Name,Description,Instructions,Provider,Model,Enabled,Version,CreatedUtc,UpdatedUtc,AllowDocuments,Icon,Blocked,DailyCalls,Seconds,DailyUsd,MonthlyUsd,PackageJson)
                VALUES ('11111111-1111-1111-1111-111111111111','Reader','','My prompt',0,'gpt-5.4-mini',1,5,
                        '2026-12-19 10:00:00','2026-12-19 10:01:00',0,2,15,3,30,'1','5',$manifest);
                """;
            command.Parameters.AddWithValue("$manifest", manifest);
            command.ExecuteNonQuery();
        }
        new SqlitePreferences(root).Open();
        var store = new WritingStore(root);
        var profile = Assert.Single(store.Profiles());
        Assert.Equal("1.0.0", profile.Package!.Version);
        Assert.Equal("My prompt", profile.Instructions);
        Assert.Null(profile.Previous);
        Assert.Empty(store.Templates());
        Assert.Equal(11L, Query(Path.Combine(root, "Backups", "pre-upgrade.db"), "SELECT count(*) FROM __EFMigrationsHistory"));
    }

    [Fact]
    public void PackageUpgradePreservesExistingProfilesAndBackup()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(Database)!);
        using (var db = SqlitePreferences.Connect(Database, SqliteOpenMode.ReadWriteCreate))
        using (var context = SqlitePreferences.Context(db))
            context.Database.Migrate("20261222060442_ConnectedAttempts");
        Query(Database, """
            INSERT INTO Agents (Id,Name,Description,Instructions,Provider,Model,Enabled,Version,CreatedUtc,UpdatedUtc,AllowDocuments,Icon,Blocked,DailyCalls,Seconds,DailyUsd,MonthlyUsd)
            VALUES ('11111111-1111-1111-1111-111111111111','Reader','','Check.',0,'gpt-5.4-mini',1,5,
                    '2026-12-19 10:00:00','2026-12-19 10:01:00',1,2,8,3,30,'1','5');
            """);
        new SqlitePreferences(root).Open();
        var profile = Assert.Single(new WritingStore(root).Profiles());
        Assert.Null(profile.Package);
        Assert.Equal(5, profile.Version);
        Assert.Equal(3, profile.Options.DailyCalls);
        Assert.True(profile.AllowDocuments);
        Assert.Equal(10L, Query(Path.Combine(root, "Backups", "pre-upgrade.db"), "SELECT count(*) FROM __EFMigrationsHistory"));
    }

    [Fact]
    public void CompanionUpgradeAndCrashRecoveryDoNotReplayOrReassign()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(Database)!);
        using (var db = SqlitePreferences.Connect(Database, SqliteOpenMode.ReadWriteCreate))
        using (var context = SqlitePreferences.Context(db))
            context.Database.Migrate("20261222055241_AgentOptions");
        Query(Database, """
            INSERT INTO Tasks (Id,ReviewId,Revision,Agent,AgentVersion,Provider,Model,Stage,Failure,UpdatedUtc,BuiltInKey)
            VALUES ('11111111-1111-1111-1111-111111111111','22222222-2222-2222-2222-222222222222',
                    '33333333-3333-3333-3333-333333333333','Study Buddy',1,0,'gpt-5.4-mini',2,0,'2026-12-19 10:00:00','builtin:study');
            INSERT INTO Results (TaskId,Text) VALUES ('11111111-1111-1111-1111-111111111111','Original notes');
            """);
        new SqlitePreferences(root).Open();
        Assert.Equal(9L, Query(Path.Combine(root, "Backups", "pre-upgrade.db"), "SELECT count(*) FROM __EFMigrationsHistory"));
        var store = new WritingStore(root);
        var attempt = Guid.NewGuid();
        store.BeginConnected(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), attempt, "Study Buddy", new string('C', 64));
        new SqlitePreferences(root).Open();
        var rows = store.History();
        var native = Assert.Single(rows, x => !x.Connected);
        Assert.Equal("Original notes", store.Result(native.Id));
        var interrupted = Assert.Single(rows, x => x.Connected);
        Assert.Equal(attempt, interrupted.ExternalId);
        Assert.NotEqual(native.InstanceKey, interrupted.InstanceKey);
        Assert.Contains("Outcome unknown", interrupted.Status);
        Assert.False(interrupted.CanRepeat);
    }

    [Fact]
    public void AgentSetupUpgradePreservesVersionAndAccessFromE1()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(Database)!);
        using (var db = SqlitePreferences.Connect(Database, SqliteOpenMode.ReadWriteCreate))
        using (var context = SqlitePreferences.Context(db))
            context.Database.Migrate("20261222053517_StableAgentKeys");
        Query(Database, """
            INSERT INTO Agents (Id,Name,Description,Instructions,Provider,Model,Enabled,Version,CreatedUtc,UpdatedUtc,AllowDocuments)
            VALUES ('11111111-1111-1111-1111-111111111111','Reviewer','','Check.',0,'gpt-5.4-mini',0,3,
                    '2026-12-19 10:00:00','2026-12-19 10:01:00',1);
            """);
        new SqlitePreferences(root).Open();
        var profile = Assert.Single(new WritingStore(root).Profiles());
        Assert.Equal(default, profile.Options);
        Assert.True(profile.AllowDocuments);
        Assert.False(profile.Enabled);
        Assert.Equal(3, profile.Version);
        Assert.Equal(8L, Query(Path.Combine(root, "Backups", "pre-upgrade.db"), "SELECT count(*) FROM __EFMigrationsHistory"));
    }

    [Fact]
    public void RegistryMigrationRefusesCollidingUsageWithoutLosingEitherRecord()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(Database)!);
        using (var db = SqlitePreferences.Connect(Database, SqliteOpenMode.ReadWriteCreate))
        using (var context = SqlitePreferences.Context(db))
            context.Database.Migrate("20261220150819_AgentUsage");
        Query(Database, """
            INSERT INTO UsageDays (Day,Agent,Calls,Input,Output,MissingInput,MissingOutput,Usd,UnknownCost)
            VALUES ('2026-12-19','Writing Assistant',1,123,80,0,0,'0.032',0),
                   ('2026-12-19','builtin:writing',1,12,10,0,0,'0.011',0);
            """);
        Assert.Throws<PreferencesUnavailableException>(() => new SqlitePreferences(root).Open());
        foreach (var path in new[] { Database, Path.Combine(root, "Backups", "pre-upgrade.db") })
        {
            Assert.Equal(7L, Query(path, "SELECT count(*) FROM __EFMigrationsHistory"));
            Assert.Equal(2L, Query(path, "SELECT count(*) FROM UsageDays"));
            Assert.Equal(0L, Query(path, "SELECT count(*) FROM pragma_table_info('Tasks') WHERE name='BuiltInKey'"));
        }
    }

    [Fact]
    public void RegistryUpgradePreservesLabelsResultsAndCostsWithoutGuessingUnknownIdentities()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(Database)!);
        using (var db = SqlitePreferences.Connect(Database, SqliteOpenMode.ReadWriteCreate))
        using (var context = SqlitePreferences.Context(db))
            context.Database.Migrate("20261220150819_AgentUsage");
        Query(Database, """
            INSERT INTO Tasks (Id,ReviewId,Revision,Agent,AgentVersion,Provider,Model,Stage,Failure,UpdatedUtc)
            VALUES ('11111111-1111-1111-1111-111111111111','22222222-2222-2222-2222-222222222222',
                    '33333333-3333-3333-3333-333333333333','Study Buddy',1,0,'gpt-5.4-mini',2,0,'2026-12-19 10:00:00'),
                   ('11111111-1111-1111-1111-111111111112','22222222-2222-2222-2222-222222222223',
                    '33333333-3333-3333-3333-333333333333','study buddy',1,0,'gpt-5.4-mini',2,0,'2026-12-19 10:00:00');
            INSERT INTO Results (TaskId,Text) VALUES ('11111111-1111-1111-1111-111111111111','Original notes');
            INSERT INTO UsageDays (Day,Agent,Calls,Input,Output,MissingInput,MissingOutput,Usd,UnknownCost)
            VALUES ('2026-12-19','Study Buddy',1,123,80,0,0,'0.032',0),
                   ('2026-12-19','study buddy',1,12,10,0,0,'0.011',0);
            """);
        new SqlitePreferences(root).Open();
        var store = new WritingStore(root);
        Assert.Equal(7L, Query(Path.Combine(root, "Backups", "pre-upgrade.db"), "SELECT count(*) FROM __EFMigrationsHistory"));
        var tasks = store.History();
        Assert.Equal(2, tasks.Count);
        Assert.StartsWith("unassigned:", tasks.Single(x => x.AgentName == "study buddy").InstanceKey);
        var known = tasks.Single(x => x.AgentName == "Study Buddy");
        Assert.Equal(NervOS.Core.Agents.AgentKeys.Study, known.InstanceKey);
        Assert.Equal("Original notes", store.Result(known.Id));
        var usage = store.Month(new DateOnly(2026, 12, 19));
        Assert.Equal(.043m, usage.Sum(x => x.Usd));
        Assert.Equal(123L, usage.Single(x => x.Agent == known.InstanceKey).Input);
        Query(Database, "UPDATE Tasks SET Agent='Previous label' WHERE BuiltInKey='builtin:study'");
        Assert.Equal(known.InstanceKey, store.History().Single(x => x.Id == known.Id).InstanceKey);
    }

    [Theory]
    [InlineData("20261219083136_QueueLifecycle", 5L)]
    [InlineData("20261220142845_GuidedSteps", 6L)]
    public void QueueSchemaUpgradesWithoutAssigningOldResultsToRuns(string previous, long count)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(Database)!);
        using (var db = SqlitePreferences.Connect(Database, SqliteOpenMode.ReadWriteCreate))
        using (var context = SqlitePreferences.Context(db))
            context.Database.Migrate(previous);
        Query(Database, """
            INSERT INTO Tasks (Id,ReviewId,Revision,Agent,AgentVersion,Provider,Model,Stage,Failure,UpdatedUtc)
            VALUES ('11111111-1111-1111-1111-111111111111','22222222-2222-2222-2222-222222222222',
                    '33333333-3333-3333-3333-333333333333','Study Buddy',1,0,'gpt-5.4-mini',2,0,'2026-12-19 10:00:00');
            INSERT INTO Results (TaskId,Text) VALUES ('11111111-1111-1111-1111-111111111111','Existing result');
            """);
        new SqlitePreferences(root).Open();
        var store = new WritingStore(root);
        var row = Assert.Single(store.History());
        Assert.Null(row.RunId);
        Assert.Null(row.StepNumber);
        Assert.Null(row.StepName);
        Assert.Equal("Existing result", store.Result(row.Id));
        Assert.Equal(count, Query(Path.Combine(root, "Backups", "pre-upgrade.db"), "SELECT count(*) FROM __EFMigrationsHistory"));
    }

    [Fact]
    public void M4UpgradeRetainsDocumentResultAndDefaultsToTray()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(Database)!);
        using (var db = SqlitePreferences.Connect(Database, SqliteOpenMode.ReadWriteCreate))
        using (var context = SqlitePreferences.Context(db))
            context.Database.Migrate("20261219081757_DocumentResults");
        Query(Database, """
            INSERT INTO Tasks (Id,ReviewId,Revision,Agent,AgentVersion,Provider,Model,Stage,Failure,UpdatedUtc)
            VALUES ('11111111-1111-1111-1111-111111111111','22222222-2222-2222-2222-222222222222',
                    '33333333-3333-3333-3333-333333333333','Study Buddy',1,0,'gpt-5.4-mini',2,0,'2026-12-19 10:00:00');
            INSERT INTO Results (TaskId,Text,SourceName) VALUES ('11111111-1111-1111-1111-111111111111','Synthetic notes','fixture.pdf');
            """);
        new SqlitePreferences(root).Open();
        var store = new WritingStore(root);
        var saved = Assert.Single(store.History());
        Assert.Equal("fixture.pdf", saved.SourceName);
        Assert.Equal("Synthetic notes", store.Result(saved.Id));
        Assert.Equal(new DesktopOptions(), store.Options());
        Assert.Equal(4L, Query(Path.Combine(root, "Backups", "pre-upgrade.db"), "SELECT count(*) FROM __EFMigrationsHistory"));
    }

    [Fact]
    public void UpgradeFromM3KeepsTextOnlyProfilesAndPrivacy()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(Database)!);
        using (var db = SqlitePreferences.Connect(Database, SqliteOpenMode.ReadWriteCreate))
        using (var context = SqlitePreferences.Context(db))
        {
            context.Database.Migrate("20261219080123_ProfilesAndLocalOnly");
        }
        Query(Database, """
            UPDATE Preferences SET LocalOnly=1;
            INSERT INTO Agents (Id,Name,Description,Instructions,Provider,Model,Enabled,Version,CreatedUtc,UpdatedUtc)
            VALUES ('11111111-1111-1111-1111-111111111111','Reviewer','','Check.',0,'gpt-5.4-mini',1,2,
                    '2026-12-19 10:00:00','2026-12-19 10:01:00');
            """);
        new SqlitePreferences(root).Open();
        var store = new WritingStore(root);
        Assert.True(store.LocalOnly());
        var profile = Assert.Single(store.Profiles());
        Assert.Equal(2, profile.Version);
        Assert.False(profile.AllowDocuments);
        Assert.Equal(default, profile.Options);
        Assert.Equal(3L, Query(Path.Combine(root, "Backups", "pre-upgrade.db"), "SELECT count(*) FROM __EFMigrationsHistory"));
    }

    [Fact]
    public void UpgradeFromCloudWritingPreservesResultsAndOriginalLabels()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(Database)!);
        using (var db = SqlitePreferences.Connect(Database, SqliteOpenMode.ReadWriteCreate))
        using (var context = SqlitePreferences.Context(db))
        {
            context.Database.Migrate("20261219073215_CloudWriting");
        }
        Query(Database, """
            UPDATE Preferences SET Theme='Dark';
            INSERT INTO Tasks (Id,ReviewId,Revision,Agent,Provider,Model,Stage,Failure,UpdatedUtc)
            VALUES ('11111111-1111-1111-1111-111111111111','22222222-2222-2222-2222-222222222222',
                '33333333-3333-3333-3333-333333333333','Writing Assistant',0,'gpt-5.4-mini',2,0,'2026-12-19 10:00:00');
            INSERT INTO Results VALUES ('11111111-1111-1111-1111-111111111111','Synthetic M2 result');
            """);
        Assert.Equal(Theme.Dark, new SqlitePreferences(root).Open());
        var store = new WritingStore(root);
        var entry = Assert.Single(store.History());
        Assert.Equal("Writing Assistant", entry.AgentName);
        Assert.Equal(1, entry.AgentVersion);
        Assert.Equal("Synthetic M2 result", store.Result(entry.Id));
        Assert.Equal(2L, Query(Path.Combine(root, "Backups", "pre-upgrade.db"), "SELECT count(*) FROM __EFMigrationsHistory"));
    }

    [Fact]
    public void RefusesNewerDatabaseWithoutModifyingIt()
    {
        var store = new SqlitePreferences(root);
        store.Open();
        store.Save(Theme.Dark);
        Query(Database, "INSERT INTO __EFMigrationsHistory VALUES ('999999_Future','99.0')");
        var original = File.ReadAllBytes(Database);
        Assert.Throws<PreferencesUnavailableException>(() => store.Open());
        Assert.Equal(original, File.ReadAllBytes(Database));
        Assert.Equal("Dark", Query(Database, "SELECT Theme FROM Preferences"));
        Assert.Throws<PreferencesUnavailableException>(() => store.Open());
    }

    [Fact]
    public void InterruptedFirstMigrationCanResumeUnderExclusiveOwnership()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(Database)!);
        Query(Database, """
            CREATE TABLE __EFMigrationsLock (Id INTEGER PRIMARY KEY, Timestamp TEXT NOT NULL);
            INSERT INTO __EFMigrationsLock VALUES(1, '2026-01-01');
            """);
        Assert.Equal(Theme.Light, new SqlitePreferences(root).Open());
        Assert.Equal(0L, Query(Database, "SELECT count(*) FROM __EFMigrationsLock"));
    }

    [Fact]
    public void FailedMigrationRollsBackAndPreservesConsistentBackup()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(Database)!);
        Query(Database, """
            CREATE TABLE __EFMigrationsHistory (MigrationId TEXT PRIMARY KEY, ProductVersion TEXT NOT NULL);
            CREATE TRIGGER fail_migration BEFORE INSERT ON __EFMigrationsHistory
            BEGIN SELECT RAISE(ABORT, 'synthetic failure'); END;
            """);
        var store = new SqlitePreferences(root);
        Assert.Throws<PreferencesUnavailableException>(() => store.Open());
        foreach (var path in new[] { Database, Path.Combine(root, "Backups", "pre-upgrade.db") })
        {
            Assert.True(File.Exists(path));
            Assert.Equal("ok", Query(path, "PRAGMA integrity_check"));
            Assert.Equal(1L, Query(path, "SELECT count(*) FROM sqlite_schema WHERE name='fail_migration'"));
            Assert.Equal(0L, Query(path, "SELECT count(*) FROM sqlite_schema WHERE name='Preferences'"));
        }

        Query(Database, "DROP TRIGGER fail_migration");
        Assert.Equal(Theme.Light, store.Open());
    }

    public void Dispose() => Directory.Delete(root, recursive: true);
}
