using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.ResponseCompression;
using System.IO.Compression;
using FindFix.Data;
using FindFix.Models;
using Microsoft.AspNetCore.Identity;
using FindFix.Services;


// When the published app is launched from a folder other than its own
// (e.g. `dotnet /path/to/FindFix.dll`), the default content/web root
// follows the current directory and wwwroot is not found — static files
// then fall through to the authorized static-assets endpoints and
// redirect to login, leaving pages unstyled. Pin the web root to the
// wwwroot next to the dll when one exists there. This must be passed via
// WebApplicationOptions up front: calling UseWebRoot after the builder
// exists throws NotSupportedException.
var publishedWebRoot = Path.Combine(AppContext.BaseDirectory, "wwwroot");
var builder = Directory.Exists(publishedWebRoot)
    ? WebApplication.CreateBuilder(new WebApplicationOptions { Args = args, WebRootPath = publishedWebRoot })
    : WebApplication.CreateBuilder(args);

// Vercel (and most container platforms) tell the app which port to listen
// on via $PORT and route traffic to 0.0.0.0. Binding localhost or the
// ASP.NET default 8080 there gets a 502. Only honour $PORT when it is set,
// so local `dotnet run` keeps using the launch profile URLs.

var platformPort = Environment.GetEnvironmentVariable("PORT");
if (!string.IsNullOrWhiteSpace(platformPort))
{
    builder.WebHost.UseUrls($"http://0.0.0.0:{platformPort}");
}

// Refuse to start with an unconfigured database instead of failing later with a
// confusing MySQL error. The real password belongs in user secrets (development)
// or environment variables (deployment), never in appsettings.json.
var connectionString = builder.Configuration.GetConnectionString("DefaultConnection");
if (string.IsNullOrWhiteSpace(connectionString) ||
    connectionString.Contains("REPLACE_WITH_USER_SECRET", StringComparison.OrdinalIgnoreCase) ||
    connectionString.Contains("PLACEHOLDER", StringComparison.OrdinalIgnoreCase))
{
    Console.WriteLine();
    Console.WriteLine("FindFix cannot start: the database connection string is not configured.");
    Console.WriteLine("Set ConnectionStrings:DefaultConnection in user secrets, or in the");
    Console.WriteLine("ConnectionStrings__DefaultConnection environment variable on the server.");
    Console.WriteLine();
    return;
}

builder.Services.AddDbContext<AppDbContext>(options => options.UseMySql(connectionString, ServerVersion.AutoDetect(connectionString)));
builder.Services.AddTransient<IAppEmailSender, AppEmailSender>();
builder.Services.AddIdentity<ApplicationUser, IdentityRole>(options =>
{
    options.Lockout.AllowedForNewUsers = true;
    options.Lockout.MaxFailedAccessAttempts = 3;
    options.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(30);
    options.SignIn.RequireConfirmedEmail = true;
    // Password reset links are single use; keep them short lived.
    options.Tokens.PasswordResetTokenProvider = TokenOptions.DefaultProvider;
})
.AddEntityFrameworkStores<AppDbContext>()
.AddDefaultTokenProviders();

// Send signed-in users who open another role's page to a real explanation
// page instead of back to the login screen.
builder.Services.ConfigureApplicationCookie(options =>
{
    options.LoginPath = "/Account/Login";
    options.AccessDeniedPath = "/Account/AccessDenied";
    // In production the auth cookie must only travel over HTTPS.
    if (!builder.Environment.IsDevelopment())
    {
        options.Cookie.SecurePolicy = Microsoft.AspNetCore.Http.CookieSecurePolicy.Always;
    }
    options.Cookie.HttpOnly = true;
    options.Cookie.SameSite = Microsoft.AspNetCore.Http.SameSiteMode.Lax;
});

// Behind a reverse proxy / load balancer (Railway, Render, Nginx, IIS...)
// the app sees plain HTTP internally. ForwardedHeaders lets it trust the
// proxy's X-Forwarded-Proto/Host so generated links (email confirmation,
// password reset) and redirects use the real public HTTPS URL — otherwise
// confirmation emails point at http://internal-host and nobody can sign up.
builder.Services.Configure<ForwardedHeadersOptions>(options =>
{
    options.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto | ForwardedHeaders.XForwardedHost;
    // Trust any proxy: the app is expected to sit behind exactly one.
    // Tighten KnownIPNetworks/KnownProxies if it is exposed directly.
    options.KnownIPNetworks.Clear();
    options.KnownProxies.Clear();
});

// Health check for the host: /health returns 200 only when the DB answers.
builder.Services.AddHealthChecks()
    .AddDbContextCheck<AppDbContext>("database");

// Compress responses (CSS/JS/HTML) — free bandwidth win in production.
builder.Services.AddResponseCompression(options =>
{
    options.EnableForHttps = true;
    options.Providers.Add<BrotliCompressionProvider>();
    options.Providers.Add<GzipCompressionProvider>();
});
builder.Services.Configure<BrotliCompressionProviderOptions>(options => options.Level = CompressionLevel.Fastest);
builder.Services.Configure<GzipCompressionProviderOptions>(options => options.Level = CompressionLevel.Fastest);

// Add services to the container. The MVC options turn on antiforgery
// validation and (via the fallback policy) require a signed-in user by
// default, so a new POST action cannot forget [ValidateAntiForgeryToken]
// and silently open a CSRF hole. Public pages opt out with [AllowAnonymous].
builder.Services.AddControllersWithViews(options =>
{
    options.Filters.Add(new Microsoft.AspNetCore.Mvc.AutoValidateAntiforgeryTokenAttribute());
});
builder.Services.AddAuthorization(options =>
{
    options.FallbackPolicy = new Microsoft.AspNetCore.Authorization.AuthorizationPolicyBuilder()
        .RequireAuthenticatedUser()
        .Build();
});


// Login cookies are encrypted with data-protection keys. Persist them so a
// restart or redeploy does not sign everybody out, and so several instances
// behind a load balancer can read each other's cookies.
var keysPath = builder.Configuration["Storage:KeysPath"];
var dataProtection = builder.Services.AddDataProtection()
    .SetApplicationName("FindFix");
if (!string.IsNullOrWhiteSpace(keysPath))
{
    var resolvedKeysPath = Path.IsPathRooted(keysPath)
        ? keysPath
        : Path.Combine(builder.Environment.ContentRootPath, keysPath);
    Directory.CreateDirectory(resolvedKeysPath);
    dataProtection.PersistKeysToFileSystem(new DirectoryInfo(resolvedKeysPath));
}

builder.Services.AddSession(options =>
{
    options.IdleTimeout = TimeSpan.FromMinutes(15);
    options.Cookie.HttpOnly = true;
    options.Cookie.IsEssential = true;
});
builder.Services.AddScoped<ImageServer>();
builder.Services.AddScoped<JobService>();
builder.Services.AddScoped<RatingService>();
builder.Services.AddSignalR();
builder.Services.AddScoped<INotificationService, NotificationService>();
builder.Services.AddRateLimiter(options =>
{
    // Password-reset mail is unbounded per address without this: one policy,
    // applied to ForgotPassword (and login-shaped endpoints later).
    options.AddFixedWindowLimiter("password-reset", limiter =>
    {
        limiter.PermitLimit = 3;
        limiter.Window = TimeSpan.FromMinutes(15);
        limiter.QueueLimit = 0;
    });
});

var app = builder.Build();

// Configure the HTTP request pipeline.
app.UseForwardedHeaders();

if (app.Environment.IsDevelopment())
{
    app.UseDeveloperExceptionPage();
}
else
{
    app.UseExceptionHandler("/Home/Error");
    app.UseHsts();
}

app.UseResponseCompression();

// Render a friendly page for 404s (and other status codes) instead of the
// browser's plain error screen. Re-executing keeps the original status code.
app.UseStatusCodePagesWithReExecute("/Home/NotFound", "?code={0}");

// HTTPS redirection only makes sense when Kestrel terminates TLS itself.
// Behind Vercel/a proxy the public scheme is already HTTPS (ForwardedHeaders
// above restores it), and forcing a redirect to an https endpoint Kestrel
// is not listening on breaks every page. Skip it on container platforms.
if (string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("PORT")))
{
    app.UseHttpsRedirection();
}

// Serve wwwroot FIRST, before authentication/authorization. Static files
// (CSS/JS/images) are public assets, not pages: if they run after the
// "authenticated by default" fallback policy, anonymous requests for
// /css/theme.css etc. get redirected to /Account/Login and every public
// page (home, login, signup) renders plain white with no styling.
app.UseStaticFiles();

// Uploaded photos live outside wwwroot when Storage:Root is configured,
// so they survive a redeploy.
app.UseConfiguredUploads();
app.UseRouting();
app.UseSession();
app.UseAuthentication();
app.UseRateLimiter();
app.UseAuthorization();

app.MapStaticAssets();

app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}")
    .WithStaticAssets();

app.MapHub<FindFix.Hubs.NotificationHub>("/hubs/notifications");
// Health checks must be reachable anonymously (platform probes + Docker
// HEALTHCHECK), so they opt out of the authenticated-by-default policy.
app.MapHealthChecks("/health").AllowAnonymous();

using (var scope = app.Services.CreateScope())
{
    var startupLog = scope.ServiceProvider.GetRequiredService<ILoggerFactory>()
        .CreateLogger("FindFix.Startup");

    // Accounts need a confirmed email, so a deployment with no mail server is a
    // dead end for new users. Say so loudly at startup rather than at sign-up.
    var emailHost = app.Configuration["Email:Host"];
    var emailFrom = app.Configuration["Email:From"];
    if (!app.Environment.IsDevelopment() &&
        (string.IsNullOrWhiteSpace(emailHost) || string.IsNullOrWhiteSpace(emailFrom)))
    {
        startupLog.LogError(
            "Email is not configured. New users cannot confirm their accounts. " +
            "Set Email:Host, Email:From, Email:Username and Email:Password in the environment.");
    }

    var roleManager = scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole>>();
    string[] roles = { "Customer", "Technician", "Admin" };
    foreach (var role in roles)
    {
        if (!await roleManager.RoleExistsAsync(role))
        {
            await roleManager.CreateAsync(new IdentityRole(role));
        }
    }

    // Keep the app focused on the FUTA campus: one state, all campus areas
    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
    var startupLogger = scope.ServiceProvider.GetRequiredService<ILoggerFactory>()
        .CreateLogger("FindFix.Startup");

    // Apply pending EF migrations automatically in production so a fresh
    // deploy (empty MySQL volume) comes up with the full schema instead of
    // crashing on the first query. Set ApplyMigrations=false to manage
    // migrations yourself (e.g. in CI: dotnet ef database update).
    var applyMigrations = builder.Configuration.GetValue("Database:ApplyMigrations", !app.Environment.IsDevelopment());
    if (applyMigrations)
    {
        try
        {
            await db.Database.MigrateAsync();
            startupLogger.LogInformation("Database migrations applied.");
        }
        catch (Exception ex)
        {
            startupLogger.LogError(ex, "Failed to apply database migrations. See README deployment notes.");
            throw;
        }
    }
    else
    {
        startupLogger.LogInformation("Database:ApplyMigrations is off; assuming migrations are managed externally.");
    }

    var seedLogger = scope.ServiceProvider.GetRequiredService<ILoggerFactory>()
        .CreateLogger("FindFix.LocationSeeder");
    await LocationSeeder.ApplyAsync(db, seedLogger);

    // Make sure the full service catalogue exists for the dropdowns
    await ServiceSeeder.ApplyAsync(db, seedLogger);
}

// Development-only nicety: if another copy is already listening, print a
// friendly message instead of Kestrel's stack trace. In production the
// platform owns the port, and this probe can false-positive (e.g. the
// platform binds first), so it is skipped entirely.
if (!app.Environment.IsDevelopment())
{
    app.Run();
    return;
}

var configuredUrls = (Environment.GetEnvironmentVariable("ASPNETCORE_URLS")
        ?? builder.Configuration["urls"]
        ?? "https://localhost:7242;http://localhost:5168")
    .Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

var busyPorts = new List<string>();
foreach (var rawUrl in configuredUrls)
{
    if (!Uri.TryCreate(rawUrl, UriKind.Absolute, out var uri))
    {
        continue;
    }

    var address = uri.Host is "localhost" or "127.0.0.1" or "*" or "+"
        ? System.Net.IPAddress.Loopback
        : System.Net.IPAddress.Any;

    try
    {
        var probe = new System.Net.Sockets.TcpListener(address, uri.Port) { ExclusiveAddressUse = true };
        probe.Start();
        probe.Stop();
    }
    catch (System.Net.Sockets.SocketException)
    {
        busyPorts.Add(uri.Port.ToString());
    }
}

if (busyPorts.Count > 0)
{
    Console.WriteLine();
    var portList = string.Join(" and ", busyPorts);
    Console.WriteLine(busyPorts.Count == 1
        ? $"FindFix cannot start: port {portList} is already in use."
        : $"FindFix cannot start: ports {portList} are already in use.");
    Console.WriteLine("Another copy of the app is still running. Close that window, or run this in PowerShell:");
    Console.WriteLine("  Get-NetTCPConnection -LocalPort 5168,7242 -State Listen | ForEach-Object { Stop-Process -Id $_.OwningProcess -Force }");
    Console.WriteLine();
    return;
}

app.Run();
