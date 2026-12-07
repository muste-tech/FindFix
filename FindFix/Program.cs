using Microsoft.EntityFrameworkCore;
using FindFix.Data;
using FindFix.Models;
using Microsoft.AspNetCore.Identity;
using FindFix.Services;


var builder = WebApplication.CreateBuilder(args);
var connectionString = builder.Configuration.GetConnectionString("DefaultConnection");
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

// Add services to the container.
builder.Services.AddControllersWithViews();
builder.Services.AddDistributedMemoryCache();
builder.Services.AddSession(options =>
{
    options.IdleTimeout = TimeSpan.FromMinutes(15);
    options.Cookie.HttpOnly = true;
    options.Cookie.IsEssential = true;
});
builder.Services.AddScoped<ImageServer>();
builder.Services.AddSignalR();
builder.Services.AddScoped<INotificationService, NotificationService>();

var app = builder.Build();

// Configure the HTTP request pipeline.
if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Home/Error");
    app.UseHsts();
}

app.UseHttpsRedirection();
app.UseRouting();
app.UseSession();
app.UseAuthentication();
app.UseAuthorization();

app.MapStaticAssets();

app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}")
    .WithStaticAssets();

app.MapHub<FindFix.Hubs.NotificationHub>("/hubs/notifications");

using (var scope = app.Services.CreateScope())
{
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
        .CreateLogger("FindFix.LocationSeeder");
    await LocationSeeder.ApplyAsync(db, startupLogger);

    // Make sure the full service catalogue exists for the dropdowns
    await ServiceSeeder.ApplyAsync(db, startupLogger);
}

// Check the ports before starting. If another copy of FindFix is already listening, Kestrel would
// fail with a long stack trace; a plain message is far more useful while developing.
// app.Urls is empty until the server starts, so read the launch profile / config instead.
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
