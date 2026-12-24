using DocumentRecords.Core.Models;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace DocumentRecords.Core.Data;

public class DocumentRepository
{
    private readonly AppPaths _paths;

    public DocumentRepository(AppPaths paths)
    {
        _paths = paths;
        EnsureSchema();
    }

    public AppPaths Paths => _paths;

    private AppDbContext Open() => AppDbContext.Create(_paths.DatabaseFile);

    /// <summary>Creates the database, and upgrades databases made by version 1.0.</summary>
    public void EnsureSchema()
    {
        using var db = Open();
        db.Database.EnsureCreated();
        var conn = (SqliteConnection)db.Database.GetDbConnection();
        conn.Open();
        foreach (var column in new[] { "SnoozedUntil", "ScanOriginalName" })
        {
            using var cmd = conn.CreateCommand();
            cmd.CommandText = $"SELECT COUNT(*) FROM pragma_table_info('Documents') WHERE name='{column}'";
            if (Convert.ToInt32(cmd.ExecuteScalar()) == 0)
            {
                cmd.CommandText = $"ALTER TABLE Documents ADD COLUMN {column} TEXT NULL";
                cmd.ExecuteNonQuery();
            }
        }
        using (var cmd = conn.CreateCommand())
        {
            cmd.CommandText = """
                CREATE TABLE IF NOT EXISTS Activity (
                    Id INTEGER NOT NULL CONSTRAINT PK_Activity PRIMARY KEY AUTOINCREMENT,
                    DocumentId INTEGER NOT NULL,
                    At TEXT NOT NULL,
                    Kind TEXT NOT NULL,
                    Text TEXT NOT NULL);
                CREATE INDEX IF NOT EXISTS IX_Activity_DocumentId ON Activity (DocumentId);
                """;
            cmd.ExecuteNonQuery();
        }
    }

    public async Task<List<DocumentRecord>> GetAllAsync()
    {
        await using var db = Open();
        var list = await db.Documents.AsNoTracking().ToListAsync();
        return list.OrderBy(d => d.ExpiryDate ?? DateOnly.MaxValue).ThenBy(d => d.HolderName).ToList();
    }

    public async Task<DocumentRecord?> GetAsync(int id)
    {
        await using var db = Open();
        return await db.Documents.AsNoTracking().FirstOrDefaultAsync(d => d.Id == id);
    }

    public async Task<DocumentRecord> SaveAsync(DocumentRecord record, string? activityText = null,
        ActivityKind? kind = null)
    {
        await using var db = Open();
        var isNew = record.Id == 0;
        record.UpdatedAt = DateTime.Now;
        if (isNew)
        {
            record.CreatedAt = DateTime.Now;
            db.Documents.Add(record);
        }
        else
        {
            db.Documents.Update(record);
        }
        await db.SaveChangesAsync();
        db.Activity.Add(new ActivityEntry
        {
            DocumentId = record.Id,
            Kind = kind ?? (isNew ? ActivityKind.Created : ActivityKind.Updated),
            Text = activityText ?? (isNew ? "Record created" : "Details edited")
        });
        await db.SaveChangesAsync();
        return record;
    }

    public async Task AddActivityAsync(int documentId, ActivityKind kind, string text)
    {
        await using var db = Open();
        db.Activity.Add(new ActivityEntry { DocumentId = documentId, Kind = kind, Text = text });
        await db.SaveChangesAsync();
    }

    /// <summary>Adds a "Status changed to Expired" entry, dated on the expiry day, for documents that expired since the last check.</summary>
    public async Task LogExpiriesAsync(DateOnly today)
    {
        await using var db = Open();
        var expired = await db.Documents.AsNoTracking()
            .Where(d => d.ExpiryDate != null && d.ExpiryDate < today).Select(d => new { d.Id, d.ExpiryDate }).ToListAsync();
        if (expired.Count == 0) return;
        var ids = expired.Select(e => e.Id).ToList();
        var logged = await db.Activity.Where(a => a.Kind == ActivityKind.Expired && ids.Contains(a.DocumentId))
            .Select(a => a.DocumentId).ToListAsync();
        foreach (var e in expired.Where(e => !logged.Contains(e.Id)))
            db.Activity.Add(new ActivityEntry
            {
                DocumentId = e.Id, Kind = ActivityKind.Expired, Text = "Status changed to Expired",
                At = e.ExpiryDate!.Value.ToDateTime(TimeOnly.MinValue)
            });
        await db.SaveChangesAsync();
    }

    public async Task<List<ActivityEntry>> GetActivityAsync(int documentId)
    {
        await using var db = Open();
        var list = await db.Activity.AsNoTracking().Where(a => a.DocumentId == documentId).ToListAsync();
        return list.OrderByDescending(a => a.At).ThenByDescending(a => a.Id).ToList();
    }

    public async Task SetSnoozeAsync(int id, DateOnly? until)
    {
        await using var db = Open();
        var doc = await db.Documents.FindAsync(id);
        if (doc is null) return;
        doc.SnoozedUntil = until;
        await db.SaveChangesAsync();
        if (until is not null)
            await AddActivityAsync(id, ActivityKind.Snoozed, $"Reminder snoozed until {until:dd MMM yyyy}");
    }

    public async Task DeleteAsync(DocumentRecord record)
    {
        await using var db = Open();
        var existing = await db.Documents.FindAsync(record.Id);
        if (existing is null) return;
        db.Documents.Remove(existing);
        db.Activity.RemoveRange(db.Activity.Where(a => a.DocumentId == record.Id));
        await db.SaveChangesAsync();
        DeleteScan(existing.ScanFileName);
    }

    /// <summary>Copies a scan into the app's scans folder and returns the stored file name.</summary>
    public string ImportScan(string sourceFile)
    {
        var name = $"{Guid.NewGuid():N}{Path.GetExtension(sourceFile).ToLowerInvariant()}";
        File.Copy(sourceFile, _paths.ScanPath(name));
        return name;
    }

    public void DeleteScan(string? fileName)
    {
        if (string.IsNullOrEmpty(fileName)) return;
        var path = _paths.ScanPath(Path.GetFileName(fileName));
        if (File.Exists(path)) File.Delete(path);
    }
}
