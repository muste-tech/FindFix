using System.Text;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.AspNetCore.WebUtilities;
using FindFix.Data;
using FindFix.Models;
using FindFix.Models.ViewModels;
using Microsoft.EntityFrameworkCore;
using FindFix.Services;

namespace FindFix.Controllers;
[Authorize]
public class AccountController : Controller
{
   private readonly UserManager<ApplicationUser> _userManager;
   private readonly SignInManager<ApplicationUser> _signInManager;
   private readonly AppDbContext _context;
   private readonly IAppEmailSender _emailSender;
   private readonly IWebHostEnvironment _env;
   private readonly ILogger<AccountController> _logger;
   public AccountController(UserManager<ApplicationUser> userManager,
    SignInManager<ApplicationUser> signInManager, AppDbContext context,
    IAppEmailSender emailSender, IWebHostEnvironment env, ILogger<AccountController> logger)
   {
        _userManager = userManager;
        _signInManager = signInManager;
        _context = context;
        _emailSender = emailSender;
        _env = env;
        _logger = logger;
   }

    /// <summary>
    /// Shown when a signed-in user opens a page that belongs to another role.
    /// Without this, Identity would send them back to the login page even
    /// though they are already logged in, which looks like a bug.
    /// </summary>
    [AllowAnonymous]
    [HttpGet]
    public IActionResult AccessDenied(string? returnUrl)
    {
        ViewBag.ReturnUrl = returnUrl;
        return View();
    }

    [AllowAnonymous]
    [HttpGet]
    public IActionResult Register(string? role)
    {
        // The home page sends people here with the role already chosen
        return View(new RegisterViewModel
        {
            Role = role == "Technician" ? "Technician" : "Customer"
        });
    }

    [AllowAnonymous]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Register(RegisterViewModel model)
    {
       if (!ModelState.IsValid)
       {
        return View(model);
       }
       await using var transaction = await _context.Database.BeginTransactionAsync();
        try
        {
               var user = new ApplicationUser
       {
           UserName = model.Email,
           Email = model.Email,
           FullName = model.FullName
       };

       var result = await _userManager.CreateAsync(user, model.Password);
       if (!result.Succeeded)
       {
       foreach (var error in result.Errors)
            {
                ModelState.AddModelError(string.Empty, error.Description);
            }
            return View(model);
       }
       var role = model.Role == "Technician" ? "Technician" : "Customer";
       var roleResult = await _userManager.AddToRoleAsync(user, role);
       if (!roleResult.Succeeded)
       {
           foreach (var error in roleResult.Errors)
           {
               ModelState.AddModelError(string.Empty, error.Description);
           }
           return View(model);
       }
       if (role == "Customer")
       {
        _context.Customers.Add(new Customer
        {
            UserId = user.Id,
            DateRegistered = DateTime.UtcNow,
        });
       }
       else if (role == "Technician")
        {
           _context.Technicians.Add(new Technician
            {
                UserId = user.Id,
                DateRegistered = DateTime.UtcNow,
                IsAvailable = true
            });
        }
        await _context.SaveChangesAsync();
        await transaction.CommitAsync();

        _logger.LogInformation("New {Role} registered: {UserId}", role, user.Id);

        var token = await _userManager.GenerateEmailConfirmationTokenAsync(user);
        var link = Url.Action("ConfirmEmail", "Account",
            new { userId = user.Id, token = WebEncoders.Base64UrlEncode(Encoding.UTF8.GetBytes(token)) },
            Request.Scheme)!;

        var sent = await _emailSender.SendAsync(
            user.Email!,
            "Confirm your FindFix account",
            $"<p>Welcome to FindFix, {user.FullName}.</p>" +
            $"<p>Please confirm your email by clicking <a href=\"{link}\">this link</a>.</p>");

        if (sent)
        {
            TempData["Message"] = "Account created. Check your email to confirm it before logging in.";
        }
        else if (_env.IsDevelopment())
        {
            // Local development without a mail server: show the link so signup is not a dead end.
            _logger.LogWarning("Confirmation email not sent. Link: {Link}", link);
            TempData["ConfirmLink"] = link;
            TempData["Message"] = "Mail server not configured. Use the confirmation link below to finish signing up.";
        }
        else
        {
            TempData["Message"] = "Account created, but we could not send the confirmation email. Please contact support.";
        }

        return RedirectToAction("Login");
        }
        catch (Exception ex)
        {
            // No commitAsync was reached, so the transaction is rolled back
            _logger.LogError(ex, "Registration failed for {Email}", model.Email);
             ModelState.AddModelError(string.Empty, "Registration failed, please try again");
             return View(model);
        }
    }

    [AllowAnonymous]
    [HttpGet]
    public async Task<IActionResult> ConfirmEmail(string? userId, string? token)
    {
        if (string.IsNullOrWhiteSpace(userId) || string.IsNullOrWhiteSpace(token))
        {
            return RedirectToAction("InvalidConfirmation");
        }
        var user = await _userManager.FindByIdAsync(userId);
        if (user == null)
        {
            return RedirectToAction("InvalidConfirmation");
        }
        if (user.EmailConfirmed)
        {
            TempData["Message"] = "Your email is already confirmed. You can log in.";
            return RedirectToAction("Login");
        }

        string decoded;
        try
        {
            decoded = Encoding.UTF8.GetString(WebEncoders.Base64UrlDecode(token));
        }
        catch (FormatException)
        {
            return RedirectToAction("InvalidConfirmation");
        }

        var result = await _userManager.ConfirmEmailAsync(user, decoded);
        if (!result.Succeeded)
        {
            _logger.LogWarning("Email confirmation failed for {UserId}: {Errors}",
                userId, string.Join("; ", result.Errors.Select(e => e.Description)));
            TempData["Message"] = "That confirmation link has expired. Log in to request a new one.";
            return RedirectToAction("Login");
        }

        TempData["Message"] = "Email confirmed. You can log in now.";
        return RedirectToAction("Login");
    }

    [AllowAnonymous]
    [HttpGet]
    public IActionResult InvalidConfirmation()
    {
        return View();
    }

    [AllowAnonymous]
    [HttpGet]
    public IActionResult Login()
    {
        return View();
    }

    [AllowAnonymous]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Login(LoginViewModel model, string? returnUrl = null)
    {
        if (!ModelState.IsValid)
        {
            return View(model);
        }
        var result = await _signInManager.PasswordSignInAsync(
            model.Email, model.Password, model.RememberMe, lockoutOnFailure: true );
            if (result.IsNotAllowed)
        {
            ModelState.AddModelError("", "Please confirm your email first. check your inbox.");
            return View(model);
        }
        if(result.IsLockedOut)
        {
            ModelState.AddModelError("", "Too many failed attempts, try again later");
            return View (model) ;
        }

            if (!result.Succeeded)
        {
            ModelState.AddModelError(string.Empty, "Invalid Email or Password");
            return View(model);
        }
        var user = await _userManager.FindByEmailAsync(model.Email);
        if (user == null)
        {
            // Signed in but the account vanished mid-request (deleted between
            // password check and lookup) — fall through to Home, don't throw.
            return RedirectToAction("Index", "Home");
        }
        if (!string.IsNullOrWhiteSpace(returnUrl) && Url.IsLocalUrl(returnUrl))
        {
            return Redirect (returnUrl);
        }
        if (await _userManager.IsInRoleAsync(user, "Customer"))
        {
            return RedirectToAction("Index", "Customer");
        }
        else if (await _userManager.IsInRoleAsync(user, "Technician"))
        {
          var technician = await _context.Technicians.FirstOrDefaultAsync(t => t.UserId == user.Id);
          if (technician != null && !technician.IsProfileComplete)
          {
            return RedirectToAction("CompleteProfile", "Technician");
          }
            return RedirectToAction("Index", "Technician");
        }
         else if (await _userManager.IsInRoleAsync(user, "Admin"))
        {
            return RedirectToAction("Index", "Admin");
        }
        return RedirectToAction("Index", "Home");
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Logout ()
    {
        await _signInManager.SignOutAsync();
        return RedirectToAction ("Index", "Home");
    }

    [AllowAnonymous]
    [HttpGet]
    public IActionResult ForgotPassword()
    {
        return View();
    }

    [AllowAnonymous]
    [HttpPost]
    [ValidateAntiForgeryToken]
    [EnableRateLimiting("password-reset")]
    public async Task<IActionResult> ForgotPassword(string email)
    {
        if (string.IsNullOrWhiteSpace(email))
        {
            return View();
        }

        var user = await _userManager.FindByEmailAsync(email.Trim());

        // Never reveal whether an account exists: always end on the same page.
        // The email is only sent when the account is there and confirmed.
        if (user != null && await _userManager.IsEmailConfirmedAsync(user))
        {
            var token = await _userManager.GeneratePasswordResetTokenAsync(user);
            var link = Url.Action("ResetPassword", "Account",
                new { email = user.Email, token = WebEncoders.Base64UrlEncode(Encoding.UTF8.GetBytes(token)) },
                Request.Scheme)!;

            var sent = await _emailSender.SendAsync(
                user.Email!,
                "Reset your FindFix password",
                $"<p>Hello {user.FullName},</p>" +
                $"<p>Use this link to choose a new password. It can only be used for a short time.</p>" +
                $"<p><a href=\"{link}\">Reset my password</a></p>" +
                "<p>If you did not ask for this, you can ignore this message.</p>");

            if (!sent && _env.IsDevelopment())
            {
                _logger.LogWarning("Password reset email not sent. Link: {Link}", link);
                TempData["DevResetLink"] = link;
            }
        }

        return RedirectToAction("ForgotPasswordConfirmation");
    }

    [AllowAnonymous]
    [HttpGet]
    public IActionResult ForgotPasswordConfirmation()
    {
        return View();
    }

    [AllowAnonymous]
    [HttpGet]
    public async Task<IActionResult> ResetPassword(string? email, string? token)
    {
        if (string.IsNullOrWhiteSpace(email) || string.IsNullOrWhiteSpace(token))
        {
            return RedirectToAction("ForgotPassword");
        }
        var user = await _userManager.FindByEmailAsync(email);
        if (user == null || !await IsTokenValidAsync(user, token))
        {
            TempData["Message"] = "That reset link is invalid or has expired. Please request a new one.";
            return RedirectToAction("ForgotPassword");
        }
        ViewBag.Email = user.Email;
        ViewBag.Token = token;
        return View();
    }

    [AllowAnonymous]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ResetPassword(string email, string token, string password, string confirmPassword)
    {
        var user = string.IsNullOrWhiteSpace(email) ? null : await _userManager.FindByEmailAsync(email);
        if (user == null || string.IsNullOrWhiteSpace(token) || !await IsTokenValidAsync(user, token))
        {
            TempData["Message"] = "That reset link is invalid or has expired. Please request a new one.";
            return RedirectToAction("ForgotPassword");
        }

        ViewBag.Email = user.Email;
        ViewBag.Token = token;

        if (password != confirmPassword)
        {
            ViewBag.Error = "The passwords do not match.";
            return View();
        }

        string decoded;
        try
        {
            decoded = Encoding.UTF8.GetString(WebEncoders.Base64UrlDecode(token));
        }
        catch (FormatException)
        {
            TempData["Message"] = "That reset link is invalid. Please request a new one.";
            return RedirectToAction("ForgotPassword");
        }

        var result = await _userManager.ResetPasswordAsync(user, decoded, password);
        if (!result.Succeeded)
        {
            ViewBag.Error = string.Join(" ", result.Errors.Select(e => e.Description));
            return View();
        }

        TempData["Message"] = "Your password has been changed. You can log in now.";
        return RedirectToAction("Login");
    }

    private async Task<bool> IsTokenValidAsync(ApplicationUser user, string encodedToken)
    {
        try
        {
            var decoded = Encoding.UTF8.GetString(WebEncoders.Base64UrlDecode(encodedToken));
            return await _userManager.VerifyUserTokenAsync(
                user,
                _userManager.Options.Tokens.PasswordResetTokenProvider,
                UserManager<ApplicationUser>.ResetPasswordTokenPurpose,
                decoded);
        }
        catch (FormatException)
        {
            return false;
        }
    }
}
