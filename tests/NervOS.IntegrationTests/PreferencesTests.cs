using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using NervOS.Application.Ports;
using NervOS.Application.Settings;
using NervOS.Core.Settings;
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
        Assert.Equal(5L, Query(Database, "SELECT count(*) FROM __EFMigrationsHistory"));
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
