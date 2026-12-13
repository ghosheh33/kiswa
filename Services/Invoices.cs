namespace Kiswa.Services;

/// <summary>Stores invoice photos and PDFs outside wwwroot, so only the charity and the store can open them.</summary>
public class Invoices(IWebHostEnvironment env)
{
    public const long MaxBytes = 5 * 1024 * 1024;
    string Folder => Path.Combine(env.ContentRootPath, "App_Data", "invoices");

    static readonly Dictionary<string, (string Mime, byte[][] Magic)> Allowed = new()
    {
        [".jpg"] = ("image/jpeg", new[] { new byte[] { 0xFF, 0xD8, 0xFF } }),
        [".jpeg"] = ("image/jpeg", new[] { new byte[] { 0xFF, 0xD8, 0xFF } }),
        [".png"] = ("image/png", new[] { new byte[] { 0x89, 0x50, 0x4E, 0x47 } }),
        [".pdf"] = ("application/pdf", new[] { "%PDF"u8.ToArray() }),
    };

    /// <summary>Saves the file under a random name. Returns null, with a reason, if it isn't a small JPG, PNG or PDF.</summary>
    public async Task<(string? Name, string? Error)> SaveAsync(IFormFile? file, Lang L)
    {
        if (file is null || file.Length == 0) return (null, L.T("اختر صورة الفاتورة أو ملف PDF.", "Choose a photo or PDF of the invoice."));
        if (file.Length > MaxBytes) return (null, L.T("حجم الملف أكبر من 5 ميغابايت.", "The file is larger than 5 MB."));
        var ext = Path.GetExtension(file.FileName).ToLowerInvariant();
        if (!Allowed.TryGetValue(ext, out var kind)) return (null, L.T("الملف يجب أن يكون JPG أو PNG أو PDF.", "The file must be a JPG, PNG or PDF."));

        await using var ms = new MemoryStream();
        await file.CopyToAsync(ms);
        var bytes = ms.ToArray();
        if (!kind.Magic.Any(m => bytes.Length >= m.Length && bytes.AsSpan(0, m.Length).SequenceEqual(m)))
            return (null, L.T("محتوى الملف لا يطابق نوعه.", "The file's contents don't match its type."));

        Directory.CreateDirectory(Folder);
        var name = Guid.NewGuid().ToString("N") + ext;
        await File.WriteAllBytesAsync(Path.Combine(Folder, name), bytes);
        return (name, null);
    }

    public (string Path, string Mime)? Open(string? name)
    {
        if (string.IsNullOrEmpty(name) || name.Contains('/') || name.Contains('\\') || name.Contains("..")) return null;
        var ext = System.IO.Path.GetExtension(name).ToLowerInvariant();
        if (!Allowed.TryGetValue(ext, out var kind)) return null;
        var path = System.IO.Path.Combine(Folder, name);
        return File.Exists(path) ? (path, kind.Mime) : null;
    }
}
