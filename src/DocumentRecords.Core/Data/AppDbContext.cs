using DocumentRecords.Core.Models;
using Microsoft.EntityFrameworkCore;

namespace DocumentRecords.Core.Data;

public class AppDbContext(DbContextOptions<AppDbContext> options) : DbContext(options)
{
    public DbSet<DocumentRecord> Documents => Set<DocumentRecord>();
    public DbSet<ActivityEntry> Activity => Set<ActivityEntry>();

    public static AppDbContext Create(string databaseFile) =>
        new(new DbContextOptionsBuilder<AppDbContext>()
            .UseSqlite($"Data Source={databaseFile}")
            .Options);

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        var doc = modelBuilder.Entity<DocumentRecord>();
        doc.ToTable("Documents");
        doc.Property(d => d.Type).HasConversion<string>().HasMaxLength(40);
        doc.Property(d => d.Country).HasMaxLength(100);
        doc.Property(d => d.HolderName).HasMaxLength(200);
        doc.Property(d => d.DocumentNumber).HasMaxLength(100);
        doc.Ignore(d => d.DisplayType);
        doc.HasIndex(d => d.ExpiryDate);

        var act = modelBuilder.Entity<ActivityEntry>();
        act.ToTable("Activity");
        act.Property(a => a.Kind).HasConversion<string>().HasMaxLength(40);
        act.HasIndex(a => a.DocumentId);
    }
}
