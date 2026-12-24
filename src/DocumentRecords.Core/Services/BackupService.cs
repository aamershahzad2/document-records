using System.IO.Compression;
using DocumentRecords.Core.Data;
using Microsoft.Data.Sqlite;

namespace DocumentRecords.Core.Services;

public class BackupService(AppPaths paths)
{
    /// <summary>Zips the database, settings and scans into the folder. Returns the zip path.</summary>
    public string Backup(string folder)
    {
        Directory.CreateDirectory(folder);
        SqliteConnection.ClearAllPools();
        var zipPath = Path.Combine(folder, $"DocumentRecords-backup-{DateTime.Now:yyyyMMdd-HHmmss}.zip");
        using var zip = ZipFile.Open(zipPath, ZipArchiveMode.Create);
        AddIfExists(zip, paths.DatabaseFile, "documents.db");
        AddIfExists(zip, paths.SettingsFile, "settings.json");
        foreach (var file in Directory.EnumerateFiles(paths.ScansFolder))
            zip.CreateEntryFromFile(file, "scans/" + Path.GetFileName(file));
        return zipPath;
    }

    /// <summary>Replaces the current data with a backup. A safety backup of the current data is made first.</summary>
    public string Restore(string zipPath)
    {
        using (var check = ZipFile.OpenRead(zipPath))
        {
            if (check.GetEntry("documents.db") is null)
                throw new InvalidDataException("This file is not a Document Records backup.");
        }
        var safety = Backup(Path.Combine(paths.Root, "before-restore"));
        SqliteConnection.ClearAllPools();
        foreach (var file in Directory.EnumerateFiles(paths.ScansFolder)) File.Delete(file);
        using var zip = ZipFile.OpenRead(zipPath);
        foreach (var entry in zip.Entries)
        {
            if (string.IsNullOrEmpty(entry.Name)) continue;
            string target = entry.FullName switch
            {
                "documents.db" => paths.DatabaseFile,
                "settings.json" => paths.SettingsFile,
                _ when entry.FullName.StartsWith("scans/") => paths.ScanPath(Path.GetFileName(entry.Name)),
                _ => ""
            };
            if (target.Length > 0) entry.ExtractToFile(target, overwrite: true);
        }
        return safety;
    }

    public static bool IsDue(DateTime? lastBackup, DateTime now) =>
        lastBackup is null || now - lastBackup.Value >= TimeSpan.FromDays(7);

    private static void AddIfExists(ZipArchive zip, string file, string name)
    {
        if (File.Exists(file)) zip.CreateEntryFromFile(file, name);
    }
}
