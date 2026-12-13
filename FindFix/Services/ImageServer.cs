namespace FindFix.Services;

/// <summary>
/// Saves uploaded images and certificates under the configured uploads folder.
/// The returned value is the public URL (/uploads/...), never the disk path.
/// Both the extension *and* the leading bytes are checked: trusting the
/// extension alone let a renamed executable/script through.
/// </summary>
public class ImageServer
{
    private static readonly string[] AllowedImageExtensions = {".jpg", ".jpeg", ".png", ".webp"};
    private static readonly string[] AllowedDocumentExtensions = {".pdf", ".jpg", ".jpeg", ".png", ".webp"};
    private const long MaxImageBytes = 5 * 1024 * 1024;   // 5 MB
    private const long MaxDocumentBytes = 10 * 1024 * 1024; // 10 MB

    private readonly string _uploadsRoot;

    public ImageServer(IWebHostEnvironment env, IConfiguration config)
    {
        _uploadsRoot = UploadStorage.RootPath(env, config);
    }

    // Returns the web path to the saved file, or null if the file isn't allowed
    // (wrong type, wrong content, or too large). Callers surface a validation
    // error rather than silently keeping the previous file.
    public Task<string?> SaveAsync(IFormFile? file, string folder)
        => SaveCoreAsync(file, folder, AllowedImageExtensions, MaxImageBytes);

    // Certificates are usually PDFs, so documents get a wider list and a larger limit
    public Task<string?> SaveDocumentAsync(IFormFile? file, string folder)
        => SaveCoreAsync(file, folder, AllowedDocumentExtensions, MaxDocumentBytes);

    private async Task<string?> SaveCoreAsync(IFormFile? file, string folder, string[] allowed, long maxBytes)
    {
        if (file == null || file.Length == 0)
        {
            return null;
        }
        var extension = Path.GetExtension(file.FileName).ToLowerInvariant();
        if (!allowed.Contains(extension) || file.Length > maxBytes)
        {
            return null;
        }

        // Verify content matches the claimed type (first bytes only).
        await using (var sniff = file.OpenReadStream())
        {
            var header = new byte[12];
            var read = await sniff.ReadAsync(header.AsMemory(0, header.Length));
            if (read < 4 || !LooksLikeType(header.AsSpan(0, read), extension))
            {
                return null;
            }
        }

        var uploadFolder = Path.Combine(_uploadsRoot, folder);
        if (!Directory.Exists(uploadFolder))
        {
            Directory.CreateDirectory(uploadFolder);
        }

        // A random name avoids clashes and hides the original file name
        var fileName = $"{Guid.NewGuid():N}{extension}";
        var fullPath = Path.Combine(uploadFolder, fileName);
        await using var stream = new FileStream(fullPath, FileMode.Create);
        await file.CopyToAsync(stream);
        return $"{UploadStorage.RequestPath}/{folder}/{fileName}";
    }

    /// <summary>Magic-byte check per extension. GIF/exe/script payloads fail every branch.</summary>
    public static bool LooksLikeType(ReadOnlySpan<byte> header, string extension)
    {
        if (header.Length < 4)
        {
            return false;
        }
        return extension switch
        {
            ".jpg" or ".jpeg" => header[0] == 0xFF && header[1] == 0xD8 && header[2] == 0xFF,
            ".png" => header[0] == 0x89 && header[1] == 0x50 && header[2] == 0x4E && header[3] == 0x47,
            ".webp" => header.Length >= 12
                       && System.Text.Encoding.ASCII.GetString(header[..4]) == "RIFF"
                       && System.Text.Encoding.ASCII.GetString(header[8..12]) == "WEBP",
            ".pdf" => System.Text.Encoding.ASCII.GetString(header[..4]) == "%PDF",
            _ => false
        };
    }
}
