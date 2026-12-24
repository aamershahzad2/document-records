using DocumentRecords.Core.Data;
using DocumentRecords.Core.Models;

namespace DocumentRecords.Tests;

public class RepositoryTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "docrec-" + Guid.NewGuid().ToString("N"));

    [Fact]
    public async Task Saves_updates_sorts_and_deletes()
    {
        var repo = new DocumentRepository(new AppPaths(_root));
        var passport = await repo.SaveAsync(new DocumentRecord
        {
            Type = DocumentType.Passport, Country = "Pakistan", HolderName = "A", DocumentNumber = "AB1234567",
            ExpiryDate = new DateOnly(2030, 1, 1)
        });
        await repo.SaveAsync(new DocumentRecord
        {
            Type = DocumentType.NationalIdCard, Country = "Germany", HolderName = "A", DocumentNumber = "L01X00T47",
            ExpiryDate = new DateOnly(2027, 3, 1)
        });

        passport.Notes = "Renew at embassy";
        await repo.SaveAsync(passport);

        var all = await repo.GetAllAsync();
        Assert.Equal(2, all.Count);
        Assert.Equal(DocumentType.NationalIdCard, all[0].Type); // soonest first
        Assert.Equal("Renew at embassy", all[1].Notes);

        var scanSource = Path.Combine(_root, "scan.pdf");
        await File.WriteAllTextAsync(scanSource, "x");
        passport.ScanFileName = repo.ImportScan(scanSource);
        await repo.SaveAsync(passport);
        Assert.True(File.Exists(repo.Paths.ScanPath(passport.ScanFileName)));

        await repo.DeleteAsync(passport);
        Assert.Single(await repo.GetAllAsync());
        Assert.False(File.Exists(repo.Paths.ScanPath(passport.ScanFileName)));
    }

    public void Dispose()
    {
        Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
        try { Directory.Delete(_root, true); } catch { }
    }
}

public class BackupAndActivityTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "docrec-" + Guid.NewGuid().ToString("N"));

    [Fact]
    public async Task Activity_snooze_backup_and_restore()
    {
        var paths = new AppPaths(_root);
        var repo = new DocumentRepository(paths);
        var doc = await repo.SaveAsync(new DocumentRecord
        {
            Type = DocumentType.Visa, Country = "Germany", HolderName = "H", DocumentNumber = "V1",
            ExpiryDate = new DateOnly(2027, 1, 1)
        });
        await repo.SetSnoozeAsync(doc.Id, new DateOnly(2026, 12, 13));
        Assert.Equal(new DateOnly(2026, 12, 13), (await repo.GetAsync(doc.Id))!.SnoozedUntil);
        Assert.Equal(2, (await repo.GetActivityAsync(doc.Id)).Count);

        var backups = new DocumentRecords.Core.Services.BackupService(paths);
        var zip = backups.Backup(Path.Combine(_root, "bk"));
        await repo.DeleteAsync(doc);
        Assert.Empty(await repo.GetAllAsync());

        backups.Restore(zip);
        Assert.Single(await repo.GetAllAsync());
    }

    public void Dispose()
    {
        Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
        try { Directory.Delete(_root, true); } catch { }
    }
}

public class UpgradeTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "docrec-" + Guid.NewGuid().ToString("N"));

    [Fact]
    public async Task Version_1_database_is_upgraded()
    {
        var paths = new AppPaths(_root);
        _ = new DocumentRepository(paths);
        using (var c = new Microsoft.Data.Sqlite.SqliteConnection($"Data Source={paths.DatabaseFile}"))
        {
            c.Open();
            var cmd = c.CreateCommand();
            cmd.CommandText = "DROP TABLE Activity; ALTER TABLE Documents DROP COLUMN SnoozedUntil; ALTER TABLE Documents DROP COLUMN ScanOriginalName;";
            cmd.ExecuteNonQuery();
        }
        Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();

        var repo = new DocumentRepository(paths);
        var doc = await repo.SaveAsync(new DocumentRecord { Type = DocumentType.Passport, Country = "Pakistan", HolderName = "A", DocumentNumber = "AB1234567" });
        await repo.SetSnoozeAsync(doc.Id, new DateOnly(2027, 1, 1));
        Assert.Equal(2, (await repo.GetActivityAsync(doc.Id)).Count);
    }

    public void Dispose()
    {
        Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
        try { Directory.Delete(_root, true); } catch { }
    }
}
