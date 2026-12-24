namespace DocumentRecords.Core.Data;

public sealed class AppPaths
{
    public AppPaths(string rootFolder)
    {
        Root = rootFolder;
        Directory.CreateDirectory(Root);
        Directory.CreateDirectory(ScansFolder);
    }

    /// <summary>%LOCALAPPDATA%\DocumentRecords on Windows.</summary>
    public static AppPaths Default() => new(Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "DocumentRecords"));

    public string Root { get; }
    public string DatabaseFile => Path.Combine(Root, "documents.db");
    public string SettingsFile => Path.Combine(Root, "settings.json");
    public string DefaultBackupFolder => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "DocumentRecords Backups");
    public string ScansFolder => Path.Combine(Root, "scans");
    public string ScanPath(string fileName) => Path.Combine(ScansFolder, fileName);
}
