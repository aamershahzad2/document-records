using System.IO;
using DocumentRecords.Core.Services;
using Windows.Graphics.Imaging;
using Windows.Media.Ocr;
using Windows.Storage;
using Windows.Storage.Streams;

namespace DocumentRecords.App.Services;

public record OcrOutcome(ScannedFields Fields, string Text, string? Problem);

/// <summary>
/// Reads text from a photo or PDF with the OCR engine built into Windows 10/11, so nothing leaves the PC,
/// then picks out the document details.
/// </summary>
public static class OcrReader
{
    private static OcrEngine? CreateEngine()
    {
        var engine = OcrEngine.TryCreateFromUserProfileLanguages();
        if (engine is not null) return engine;
        foreach (var tag in new[] { "en-US", "en-GB", "de-DE" })
        {
            var lang = new Windows.Globalization.Language(tag);
            if (OcrEngine.IsLanguageSupported(lang) && OcrEngine.TryCreateFromLanguage(lang) is { } e) return e;
        }
        return OcrEngine.AvailableRecognizerLanguages.FirstOrDefault() is { } any ? OcrEngine.TryCreateFromLanguage(any) : null;
    }

    public static async Task<OcrOutcome> ReadAsync(string path)
    {
        var today = DateOnly.FromDateTime(DateTime.Today);
        var empty = new ScannedFields();
        try
        {
            if (!ScanPreview.IsImage(path) && !ScanPreview.IsPdf(path))
                return new(empty, "", "Only photos (JPG, PNG…) and PDFs can be read.");
            var engine = CreateEngine();
            if (engine is null)
                return new(empty, "", "Text recognition isn't available. Add an English or German language in Windows Settings › Time & language.");

            OcrOutcome? best = null;
            var bestRotation = BitmapRotation.None;
            // Try the photo as it is, then turned, in case it was taken sideways or upside down.
            foreach (var rotation in new[] { BitmapRotation.None, BitmapRotation.Clockwise90Degrees, BitmapRotation.Clockwise270Degrees, BitmapRotation.Clockwise180Degrees })
            {
                using var bitmap = await LoadBitmapAsync(path, rotation, null);
                if (bitmap is null) return new(empty, "", "The file couldn't be opened as an image.");
                var text = await RecognizeAsync(engine, bitmap);
                var fields = DocumentTextParser.Parse(text, today);
                if (best is null || fields.Score > best.Fields.Score) { best = new(fields, text, null); bestRotation = rotation; }
                if (best.Fields.FromMrz || best.Fields.Count >= 4) break;
            }

            // The <<< lines are small and usually at the bottom. If they weren't read, read the lower part again, enlarged.
            if (!best!.Fields.FromMrz)
            {
                foreach (var part in new[] { (0.55, 0.45), (0.0, 0.5) })
                {
                    try
                    {
                        using var crop = await LoadBitmapAsync(path, bestRotation, part);
                        if (crop is null) continue;
                        var extra = await RecognizeAsync(engine, crop);
                        var text = best.Text + "\n" + extra;
                        var fields = DocumentTextParser.Parse(text, today);
                        if (fields.Score > best.Fields.Score) best = new(fields, text, null);
                        if (best.Fields.FromMrz) break;
                    }
                    catch
                    {
                        // Cropping is only a second try; keep the first reading.
                    }
                }
            }
            return best;
        }
        catch (Exception ex)
        {
            return new(empty, "", "The photo couldn't be read: " + ex.Message);
        }
    }

    private static async Task<string> RecognizeAsync(OcrEngine engine, SoftwareBitmap bitmap)
    {
        var result = await engine.RecognizeAsync(bitmap);
        return string.Join('\n', result.Lines.Select(l => l.Text));
    }

    /// <param name="band">Optional (top, height) as fractions of the image: only that band is read, enlarged.</param>
    private static async Task<SoftwareBitmap?> LoadBitmapAsync(string path, BitmapRotation rotation, (double Top, double Height)? band)
    {
        IRandomAccessStream stream;
        if (ScanPreview.IsPdf(path))
        {
            var file = await StorageFile.GetFileFromPathAsync(path);
            var pdf = await Windows.Data.Pdf.PdfDocument.LoadFromFileAsync(file);
            using var page = pdf.GetPage(0);
            var mem = new InMemoryRandomAccessStream();
            await page.RenderToStreamAsync(mem, new Windows.Data.Pdf.PdfPageRenderOptions { DestinationWidth = 2400 });
            mem.Seek(0);
            stream = mem;
        }
        else
        {
            var file = await StorageFile.GetFileFromPathAsync(Path.GetFullPath(path));
            stream = await file.OpenAsync(FileAccessMode.Read);
        }

        using (stream)
        {
            var decoder = await BitmapDecoder.CreateAsync(stream);
            // Small photos read better enlarged; huge ones must fit the engine's limit.
            double longest = Math.Max(decoder.PixelWidth, decoder.PixelHeight);
            double limit = Math.Min(OcrEngine.MaxImageDimension, 4000);
            double scale = longest > limit ? limit / longest : longest < 1600 ? Math.Min(2.0, 1600 / longest) : 1.0;
            if (band is not null) scale = Math.Min(scale * 2, (OcrEngine.MaxImageDimension - 10) / longest);
            var transform = new BitmapTransform
            {
                ScaledWidth = (uint)Math.Max(1, decoder.PixelWidth * scale),
                ScaledHeight = (uint)Math.Max(1, decoder.PixelHeight * scale),
                InterpolationMode = BitmapInterpolationMode.Fant,
                Rotation = rotation
            };
            if (band is { } b)
            {
                // Bounds apply after scaling and turning, so use the turned size.
                var turned = rotation is BitmapRotation.Clockwise90Degrees or BitmapRotation.Clockwise270Degrees;
                var oriented = decoder.OrientedPixelWidth != decoder.PixelWidth;
                var w = (turned ^ oriented) ? transform.ScaledHeight : transform.ScaledWidth;
                var h = (turned ^ oriented) ? transform.ScaledWidth : transform.ScaledHeight;
                transform.Bounds = new BitmapBounds { X = 0, Y = (uint)(h * b.Top), Width = w, Height = (uint)Math.Min(h - (uint)(h * b.Top), h * b.Height) };
            }
            return await decoder.GetSoftwareBitmapAsync(BitmapPixelFormat.Bgra8, BitmapAlphaMode.Premultiplied, transform,
                ExifOrientationMode.RespectExifOrientation, ColorManagementMode.DoNotColorManage);
        }
    }
}
