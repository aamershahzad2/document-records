using System.IO;
using System.Drawing;
using System.Drawing.Imaging;
using DocumentRecords.Core.Data;
using DocumentRecords.Core.Models;

namespace Screenshots;

/// <summary>Made-up people and documents. Never put real records here: the screenshots are public.</summary>
internal static class DemoData
{
    private const string Sara = "Sara Malik", Daniel = "Daniel Weber", Lena = "Lena Weber";

    public static async Task SeedAsync(AppPaths paths)
    {
        var today = DateOnly.FromDateTime(DateTime.Today);
        var repository = new DocumentRepository(paths);

        DocumentRecord Doc(DocumentType type, string country, string holder, string number, string authority,
            int? daysLeft, int validYears, int warnDays, string? title = null, string? notes = null) => new()
        {
            Type = type, Country = country, HolderName = holder, DocumentNumber = number, IssuingAuthority = authority,
            ExpiryDate = daysLeft is { } d ? today.AddDays(d) : null,
            IssueDate = daysLeft is { } e ? today.AddDays(e).AddYears(-validYears) : today.AddYears(-validYears),
            ReminderDays = warnDays, Title = title, Notes = notes
        };

        var passport = Doc(DocumentType.Passport, "Pakistan", Sara, "XX0000001", "Directorate General of Immigration", 96, 10, 180,
            notes: "Book the renewal appointment at the consulate. Bring two photos.");
        var scan = Path.Combine(Path.GetTempPath(), "passport-sample.png");
        DrawSpecimen(scan, passport);
        passport.ScanFileName = repository.ImportScan(scan);
        passport.ScanOriginalName = Path.GetFileName(scan);
        File.Delete(scan);

        foreach (var record in new[]
        {
            passport,
            Doc(DocumentType.DrivingLicence, "Germany", Daniel, "X000SAMPLE1", "Landratsamt Musterstadt", -12, 15, 90),
            Doc(DocumentType.ResidencePermit, "Germany", Sara, "YX0000002", "Ausländerbehörde Musterstadt", 41, 3, 120),
            Doc(DocumentType.Visa, "United Kingdom", Sara, "000000003", "UK Visas and Immigration", 205, 2, 60),
            Doc(DocumentType.NationalIdCard, "Pakistan", Sara, "00000-0000000-0", "NADRA", 318, 10, 90),
            Doc(DocumentType.NationalIdCard, "Germany", Daniel, "LX0000004", "Stadt Musterstadt", 1460, 10, 90),
            Doc(DocumentType.Passport, "Germany", Daniel, "CX0000005", "Stadt Musterstadt", 2210, 10, 180),
            Doc(DocumentType.Passport, "Germany", Lena, "CX0000006", "Stadt Musterstadt", 890, 6, 180),
            Doc(DocumentType.Other, "Germany", Lena, "G 000/2020", "Standesamt Musterstadt", null, 6, 90, "Birth certificate")
        })
            await repository.SaveAsync(record);

        new AppSettings { DisplayName = Sara }.Save(paths.SettingsFile);
    }

    private static void DrawSpecimen(string file, DocumentRecord r)
    {
        using var bmp = new Bitmap(1000, 700);
        using var g = Graphics.FromImage(bmp);
        g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
        g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAlias;
        g.Clear(Color.FromArgb(232, 240, 236));
        using var ink = new SolidBrush(Color.FromArgb(30, 60, 50));
        using var soft = new SolidBrush(Color.FromArgb(110, 135, 125));
        using var photo = new SolidBrush(Color.FromArgb(196, 212, 205));
        using var small = new Font("Segoe UI", 16, GraphicsUnit.Pixel);
        using var text = new Font("Segoe UI Semibold", 27, GraphicsUnit.Pixel);
        using var head = new Font("Segoe UI Semibold", 34, GraphicsUnit.Pixel);
        using var mono = new Font("Consolas", 32, GraphicsUnit.Pixel);

        g.DrawString("SAMPLE PASSPORT", head, ink, 50, 36);
        g.FillRectangle(photo, 54, 120, 260, 340);
        g.FillEllipse(soft, 134, 180, 100, 115);
        g.FillPie(soft, 94, 315, 180, 220, 180, 180);
        var fields = new[]
        {
            ("Name", r.HolderName), ("Document number", r.DocumentNumber),
            ("Date of issue", $"{r.IssueDate:dd MMM yyyy}"), ("Date of expiry", $"{r.ExpiryDate:dd MMM yyyy}")
        };
        for (var i = 0; i < fields.Length; i++)
        {
            g.DrawString(fields[i].Item1, small, soft, 360, 118 + i * 86);
            g.DrawString(fields[i].Item2, text, ink, 358, 140 + i * 86);
        }
        g.DrawString("SPECIMEN<<NOT<A<REAL<DOCUMENT<<<<<<<<<<<<<<<", mono, ink, 48, 560);
        g.DrawString("XX0000001<0SAMPLE<<<<<<<<<<<<<<<<<<<<<<<<<<<", mono, ink, 48, 608);
        bmp.Save(file, ImageFormat.Png);
    }
}
