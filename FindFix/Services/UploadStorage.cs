using Microsoft.Extensions.FileProviders;

namespace FindFix.Services;

/// <summary>
/// Where uploaded photos and certificates are written and served from.
/// In development this is wwwroot\uploads. In deployment it can point at a
/// persistent disk or mounted volume (Storage:Root), so redeploying the app
/// does not wipe every profile and fault photo.
/// </summary>
public static class UploadStorage
{
    public const string RequestPath = "/uploads";

    /// <summary>
    /// The wwwroot folder. WebRootPath is null when the app is launched from
    /// a working directory that has no wwwroot (e.g. `dotnet app.dll` from
    /// elsewhere, or a bare publish folder) — fall back to
    /// &lt;content-root&gt;/wwwroot instead of crashing in Path.Combine.
    /// </summary>
    public static string WebRoot(IWebHostEnvironment env)
        => env.WebRootPath ?? Path.Combine(env.ContentRootPath, "wwwroot");

    /// <summary>Absolute path to the folder holding the uploads.</summary>
    public static string RootPath(IWebHostEnvironment env, IConfiguration config)
    {
        var configured = config["Storage:Root"];
        var root = string.IsNullOrWhiteSpace(configured)
            ? WebRoot(env)
            : (Path.IsPathRooted(configured)
                ? configured
                : Path.Combine(env.ContentRootPath, configured));

        return Path.Combine(root, "uploads");
    }

    /// <summary>
    /// Serves /uploads from the configured folder. When the folder is wwwroot
    /// itself the normal static-file middleware already covers it; this only
    /// adds a handler when storage has been moved elsewhere.
    /// </summary>
    public static void UseConfiguredUploads(this WebApplication app)
    {
        var env = app.Environment;
        var config = app.Configuration;
        var root = RootPath(env, config);

        var webRootUploads = Path.Combine(WebRoot(env), "uploads");
        if (string.Equals(
                Path.GetFullPath(root).TrimEnd(Path.DirectorySeparatorChar),
                Path.GetFullPath(webRootUploads).TrimEnd(Path.DirectorySeparatorChar),
                StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        Directory.CreateDirectory(root);
        app.UseStaticFiles(new StaticFileOptions
        {
            FileProvider = new PhysicalFileProvider(root),
            RequestPath = RequestPath
        });
    }
}
