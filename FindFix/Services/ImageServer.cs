
namespace FindFix.Services;
public class ImageServer
{
    private static readonly string[] AllowedImageExtensions = {".jpg", ".jpeg", ".png", ".webp"};
    private static readonly string[] AllowedDocumentExtensions = {".pdf", ".jpg", ".jpeg", ".png", ".webp"};
    private const long MaxImageBytes = 5 * 1024 * 1024;   // 5 MB
    private const long MaxDocumentBytes = 10 * 1024 * 1024; // 10 MB
    private readonly IWebHostEnvironment _env;
    public ImageServer(IWebHostEnvironment env)
    {
        _env = env;
    }
    // Returns the web path to the saved file, or null if the file isn't allowed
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
        var uploadFolder = Path.Combine(_env.WebRootPath, "uploads", folder);
        if (!Directory.Exists(uploadFolder))
        {
            Directory.CreateDirectory(uploadFolder);
        }

        // A random name avoids clashes and hides the original file name
        var fileName = $"{Guid.NewGuid():N}{extension}";
        var fullPath = Path.Combine(uploadFolder, fileName);
        await using var stream = new FileStream(fullPath, FileMode.Create);
        await file.CopyToAsync(stream);
        return $"/uploads/{folder}/{fileName}";
    }
}
