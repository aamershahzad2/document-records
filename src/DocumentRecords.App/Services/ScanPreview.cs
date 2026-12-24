using System.IO;
using System.Windows.Media.Imaging;

namespace DocumentRecords.App.Services;

public record ScanPreviewResult(BitmapSource? Image, int Pages);

public static class ScanPreview
{
    private static readonly string[] ImageExtensions = [".jpg", ".jpeg", ".png", ".bmp", ".gif", ".tif", ".tiff"];

    public static bool IsImage(string path) => ImageExtensions.Contains(Path.GetExtension(path).ToLowerInvariant());
    public static bool IsPdf(string path) => Path.GetExtension(path).Equals(".pdf", StringComparison.OrdinalIgnoreCase);

    /// <summary>Loads an image, or renders the first page of a PDF with the built-in Windows PDF renderer.</summary>
    public static async Task<ScanPreviewResult> LoadAsync(string path, int width = 1000)
    {
        try
        {
            if (!File.Exists(path)) return new(null, 0);
            if (IsImage(path))
            {
                var bmp = new BitmapImage();
                bmp.BeginInit();
                bmp.CacheOption = BitmapCacheOption.OnLoad;   // don't keep the file locked
                bmp.DecodePixelWidth = width;
                bmp.UriSource = new Uri(path);
                bmp.EndInit();
                bmp.Freeze();
                return new(bmp, 1);
            }
            if (IsPdf(path))
            {
                var file = await Windows.Storage.StorageFile.GetFileFromPathAsync(path);
                var pdf = await Windows.Data.Pdf.PdfDocument.LoadFromFileAsync(file);
                using var page = pdf.GetPage(0);
                using var stream = new Windows.Storage.Streams.InMemoryRandomAccessStream();
                await page.RenderToStreamAsync(stream, new Windows.Data.Pdf.PdfPageRenderOptions { DestinationWidth = (uint)width });
                var bmp = new BitmapImage();
                bmp.BeginInit();
                bmp.CacheOption = BitmapCacheOption.OnLoad;
                bmp.StreamSource = stream.AsStreamForRead();
                bmp.EndInit();
                bmp.Freeze();
                return new(bmp, (int)pdf.PageCount);
            }
        }
        catch
        {
            // Unreadable or protected file: show the placeholder instead.
        }
        return new(null, 0);
    }

    public static string SizeText(long bytes) => bytes switch
    {
        >= 1024 * 1024 => $"{bytes / 1024d / 1024d:0.#} MB",
        >= 1024 => $"{bytes / 1024d:0} KB",
        _ => $"{bytes} B"
    };
}
