using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace Kiswa.Data;

/// <summary>
/// Brings the database up to date with EF Core migrations, keeping its data.
/// A database made by an older Kiswa (before migrations) can't be upgraded in place: it is kept aside
/// as a backup file next to it, never deleted, and a fresh one is created.
/// </summary>
public static class Database
{
    public static void Prepare(AppDb db, ILogger log)
    {
        if (IsLegacy(db))
        {
            var file = new SqliteConnectionStringBuilder(db.Database.GetConnectionString()).DataSource;
            var backup = $"{file}.before-migrations-{DateTime.UtcNow:yyyyMMddHHmmss}";
            db.Database.CloseConnection();
            SqliteConnection.ClearAllPools();
            File.Move(file, backup);
            foreach (var extra in new[] { "-wal", "-shm" })
                if (File.Exists(file + extra)) File.Move(file + extra, backup + extra);
            log.LogWarning("The database {File} was made before migrations and was kept aside as {Backup}. A new database is created.", file, backup);
        }
        db.Database.Migrate();
    }

    /// <summary>Has Kiswa's tables but no migrations history: made by EnsureCreated.</summary>
    static bool IsLegacy(AppDb db)
    {
        if (!db.Database.CanConnect()) return false;
        var conn = db.Database.GetDbConnection();
        db.Database.OpenConnection();
        try
        {
            using var cmd = conn.CreateCommand();
            cmd.CommandText = "SELECT COUNT(*) FROM sqlite_master WHERE type = 'table' AND name IN ('Charities', '__EFMigrationsHistory')";
            var both = Convert.ToInt32(cmd.ExecuteScalar());
            cmd.CommandText = "SELECT COUNT(*) FROM sqlite_master WHERE type = 'table' AND name = '__EFMigrationsHistory'";
            var history = Convert.ToInt32(cmd.ExecuteScalar());
            return both == 1 && history == 0;
        }
        finally { db.Database.CloseConnection(); }
    }
}
