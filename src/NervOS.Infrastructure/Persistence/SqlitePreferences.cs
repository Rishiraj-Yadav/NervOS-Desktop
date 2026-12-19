using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using NervOS.Application.Ports;
using NervOS.Core.Settings;

namespace NervOS.Infrastructure.Persistence;

public sealed class SqlitePreferences(string root) : IPreferences
{
    private readonly string database = Path.Combine(root, "Data", "nervos.db");

    internal static SqliteConnection Connect(string path, SqliteOpenMode mode)
    {
        var connection = new SqliteConnection(new SqliteConnectionStringBuilder
        {
            DataSource = path,
            Mode = mode,
            Pooling = false,
            DefaultTimeout = 5
        }.ToString());
        connection.Open();
        return connection;
    }

    internal static PreferencesContext Context(SqliteConnection connection) =>
        new(new DbContextOptionsBuilder<PreferencesContext>().UseSqlite(connection).Options);

    public Theme Open() => Guard(() =>
    {
        Directory.CreateDirectory(Path.GetDirectoryName(database)!);
        var existing = File.Exists(database);
        using var connection = Connect(database, SqliteOpenMode.ReadWriteCreate);
        using var context = Context(connection);
        var known = context.Database.GetMigrations().ToArray();
        var applied = context.Database.GetAppliedMigrations().ToArray();

        // Only an exact prefix can be upgraded by this build.
        if (!applied.SequenceEqual(known.Take(applied.Length)))
            throw new PreferencesUnavailableException();

        if (applied.Length < known.Length)
        {
            if (existing)
            {
                using var check = connection.CreateCommand();
                check.CommandText = """
                    SELECT COUNT(*) FROM sqlite_schema WHERE type='table'
                    AND name NOT IN ('__EFMigrationsHistory', '__EFMigrationsLock')
                    """;
                if (applied.Length == 0 && (long)check.ExecuteScalar()! > 0)
                    throw new PreferencesUnavailableException();

                var backups = Directory.CreateDirectory(Path.Combine(root, "Backups"));
                var temp = Path.Combine(backups.FullName, $"{Guid.NewGuid():N}.db");
                using (var backup = Connect(temp, SqliteOpenMode.ReadWriteCreate))
                    connection.BackupDatabase(backup);
                File.Move(temp, Path.Combine(backups.FullName, "pre-upgrade.db"), true);

                // The app owns this profile exclusively. A crash can leave EF's SQLite lock behind.
                check.CommandText = "SELECT count(*) FROM sqlite_schema WHERE type='table' AND name='__EFMigrationsLock'";
                if ((long)check.ExecuteScalar()! != 0)
                {
                    check.CommandText = "DELETE FROM __EFMigrationsLock WHERE Id=1";
                    check.ExecuteNonQuery();
                }
            }

            context.Database.Migrate();
        }

        var theme = context.Preferences.Single(p => p.Id == 1).Theme;
        if (Enum.IsDefined(theme)) WritingStore.InterruptUnfinished(context);
        return Enum.IsDefined(theme) ? theme : throw new PreferencesUnavailableException();
    });

    public void Save(Theme theme) => Guard(() =>
    {
        using var connection = Connect(database, SqliteOpenMode.ReadWrite);
        using var context = Context(connection);
        context.Preferences.Single(p => p.Id == 1).Theme = theme;
        return context.SaveChanges();
    });

    private static T Guard<T>(Func<T> operation)
    {
        try
        {
            return operation();
        }
        catch (Exception ex) when (ex is SqliteException or DbUpdateException or IOException
            or UnauthorizedAccessException or InvalidOperationException or FormatException or InvalidCastException)
        {
            throw new PreferencesUnavailableException();
        }
    }
}
