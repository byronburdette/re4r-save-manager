using System.IO;
using Microsoft.Data.Sqlite;
using Xunit;

namespace RE4RSaveManager.Tests;

public class MigrationTests : IDisposable
{
    readonly TestWorkspace workspace = new();
    readonly Storage storage;
    string Library => Path.Combine(workspace.Root, "Library.sqlite");

    public MigrationTests()
    {
        SQLitePCL.raw.SetProvider(new SQLitePCL.SQLite3Provider_winsqlite3());
        storage = Settings.Defaults(workspace.Root, new Paths(workspace.Root, workspace.Root)).Storage;
        Bootstrap.Create(workspace.Root, SyntheticArchive.Seed);
    }

    static long Scalar(SqliteConnection db, string sql)
    {
        using var cmd = db.CreateCommand();
        cmd.CommandText = sql;
        return Convert.ToInt64(cmd.ExecuteScalar());
    }

    void Prepare(string sql)
    {
        using var db = DatabaseMigrator.Open(Library);
        Scalar(db, "PRAGMA application_id=0; PRAGMA user_version=0; " + sql);
    }

    [Fact]
    public void VersionOneGetsNativeLabelsAfterVerifiedBackup()
    {
        using (var old = DatabaseMigrator.Open(Library))
            Scalar(old, "DROP TABLE native_labels; PRAGMA user_version=1");
        using var current = DatabaseMigrator.OpenLibrary(storage);
        Assert.Equal(2, Scalar(current, "PRAGMA user_version"));
        Assert.Equal(0, Scalar(current, "SELECT count(*) FROM native_labels"));
        Assert.Equal(2, Scalar(current, "SELECT count(*) FROM saves"));
        using var backup = DatabaseMigrator.Open(Assert.Single(Directory.GetFiles(storage.LibraryBackups)));
        Assert.Equal(1, Scalar(backup, "PRAGMA user_version"));
    }

    [Fact]
    public void MigrationIncludesCommittedWalAndRunsOnlyOnce()
    {
        Prepare("DROP TABLE recycled; DROP INDEX cards;");
        using var writer = DatabaseMigrator.Open(Library);
        using (var write = writer.CreateCommand())
        {
            write.CommandText = "PRAGMA journal_mode=WAL; UPDATE saves SET label='WAL'";
            write.ExecuteNonQuery();
        }
        Assert.True(File.Exists(Library + "-wal"));
        using (var first = DatabaseMigrator.OpenLibrary(storage))
        {
            Assert.Equal(2, Scalar(first, "PRAGMA user_version"));
            Assert.Equal(2, Scalar(first, "SELECT count(*) FROM saves WHERE label='WAL'"));
            Assert.Equal(0, Scalar(first, "SELECT count(*) FROM recycled"));
        }
        using var second = DatabaseMigrator.OpenLibrary(storage);
        Assert.Equal(1, Scalar(second, "PRAGMA foreign_keys"));
        Assert.Throws<SqliteException>(() => Scalar(second, "INSERT INTO recycled VALUES(-1, 0)"));
        var backup = Assert.Single(Directory.GetFiles(storage.LibraryBackups));
        using var original = DatabaseMigrator.Open(backup);
        Assert.Equal(0, Scalar(original, "PRAGMA user_version"));
        Assert.Equal(2, Scalar(original, "SELECT count(*) FROM saves WHERE label='WAL'"));
        Assert.Equal(0, Scalar(original, "SELECT count(*) FROM sqlite_master WHERE name='recycled'"));
    }

    [Theory]
    [InlineData("PRAGMA user_version=999")]
    [InlineData("PRAGMA application_id=123")]
    [InlineData("DROP TABLE pictures")]
    [InlineData("DROP TABLE recycled; CREATE TABLE recycled(save_id INTEGER PRIMARY KEY,deleted_at INTEGER NOT NULL)")]
    [InlineData("CREATE TABLE unrelated (id INT)")]
    [InlineData("UPDATE saves SET bytes=zeroblob(4796)")]
    public void RejectsUnsupportedOrCorruptLibrariesWithoutChangingBytes(string sql)
    {
        Prepare(sql);
        var before = File.ReadAllBytes(Library);
        Assert.Throws<InvalidDataException>(() => DatabaseMigrator.OpenLibrary(storage));
        Assert.Equal(before, File.ReadAllBytes(Library));
        if (Directory.Exists(storage.LibraryBackups))
            Assert.Empty(Directory.EnumerateFileSystemEntries(storage.LibraryBackups));
    }

    [Fact]
    public void BlockedRecoveryFolderPreventsUpgrade()
    {
        Prepare("DROP TABLE recycled");
        Directory.CreateDirectory(Path.GetDirectoryName(storage.LibraryBackups)!);
        File.WriteAllText(storage.LibraryBackups, "occupied");
        var before = File.ReadAllBytes(Library);
        Assert.ThrowsAny<IOException>(() => DatabaseMigrator.OpenLibrary(storage));
        Assert.Equal(before, File.ReadAllBytes(Library));
    }

    [Fact]
    public void FailedRelationshipCheckRollsBackSchemaAndRejectsExport()
    {
        Prepare("DROP TABLE recycled; PRAGMA foreign_keys=OFF; INSERT INTO annotations VALUES(-1,'','')");
        using var db = DatabaseMigrator.Open(Library);
        Assert.Throws<InvalidDataException>(() => DatabaseMigrator.Initialize(db));
        Assert.Equal(0, Scalar(db, "PRAGMA user_version"));
        Assert.Equal(0, Scalar(db, "PRAGMA application_id"));
        Assert.Equal(0, Scalar(db, "SELECT count(*) FROM sqlite_master WHERE name='recycled'"));
        var output = Path.Combine(workspace.Root, "copy.sqlite");
        Assert.Throws<InvalidDataException>(() => BackupService.ExportVerified(db, output));
        Assert.False(File.Exists(output));
    }

    [Fact]
    public void ChangeAfterBackupInvalidatesMigration()
    {
        Prepare("DROP TABLE recycled");
        using var db = DatabaseMigrator.Open(Library);
        long revision = Scalar(db, "PRAGMA data_version");
        using (var writer = DatabaseMigrator.Open(Library))
            Scalar(writer, "UPDATE saves SET label='newer'");
        Assert.Throws<IOException>(() => DatabaseMigrator.Initialize(db, revision));
        Assert.Equal(0, Scalar(db, "PRAGMA user_version"));
        Assert.Equal(2, Scalar(db, "SELECT count(*) FROM saves WHERE label='newer'"));
    }

    [Theory]
    [InlineData("-journal")]
    [InlineData("-wal")]
    [InlineData("-shm")]
    public void ExportPreservesExistingRecoveryFiles(string suffix)
    {
        using var db = DatabaseMigrator.OpenLibrary(storage);
        string path = Path.Combine(workspace.Root, "export.sqlite");
        File.WriteAllText(path + suffix, "unrelated");
        Assert.Throws<IOException>(() => BackupService.ExportVerified(db, path));
        Assert.False(File.Exists(path));
        Assert.Equal("unrelated", File.ReadAllText(path + suffix));
    }

    public void Dispose() => workspace.Dispose();
}
