using Microsoft.AspNetCore.Mvc;

namespace FindFix.Services;
public class ImageServer
{
    private static readonly string[] AllowedExtensions = {".jpg", ".jpeg", ".png", ".webp"};
    private const long MaxBytes = 5*1024*1024; // 5 mb
    private readonly IWebHostEnvironment _env;
    public ImageServer(IWebHostEnvironment env)
    {
        _env = env;
    }
    // Returns the web path to the saved file, or null if the file isn't allowed
    public async Task<string?> SaveAsync (IFormFile? file, string folder)
    {
        if(file == null || file.Length == 0)
        {
            return null;
        }
        var extension = Path.GetExtension(file.FileName).ToLowerInvariant();
        if (!AllowedExtensions.Contains(extension) || file.Length > MaxBytes)
        {
            return null;
        }
        var uploadFolder = Path.Combine(_env.WebRootPath, "uploads", folder);
        if(!Directory.Exists(uploadFolder))
        {
            Directory.CreateDirectory(uploadFolder);
        }
        

        // A random name avoids clashes and hides the original file name
        var FileName = $"{Guid.NewGuid():N} {extension}";
        var fullPath = Path.Combine(uploadFolder, FileName);
        await using var stream = new FileStream(fullPath, FileMode.Create);
        await file.CopyToAsync(stream);
        return $"/uploads/{folder}/{FileName}";
    }
}