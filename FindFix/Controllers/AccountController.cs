using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using FindFix.Data;
using FindFix.Models;
using FindFix.Models.ViewModels;
using Microsoft.EntityFrameworkCore.Metadata.Internal;
using Microsoft.EntityFrameworkCore;
using FindFix.Services;
using System.ComponentModel;

namespace FindFix.Controllers;
public class AccountController : Controller
{
   private readonly UserManager <ApplicationUser> _userManager ;
   private readonly SignInManager <ApplicationUser> _signInManager;
   private readonly AppDbContext _context;
   private readonly CustomerQuestionBuilder _questionBuilder;
   private readonly TechnicianQuestionBuilder _technicianQuestionBuilder;
   private readonly IAppEmailSender _emailSender;
   private readonly ILogger<AccountController> _logger;
   public AccountController (UserManager <ApplicationUser> userManager,
    SignInManager <ApplicationUser> signInManager, AppDbContext context, 
    CustomerQuestionBuilder questionBuilder, 
    TechnicianQuestionBuilder technicianQuestionBuilder, IAppEmailSender emailSender, ILogger<AccountController> logger)
   {
        _userManager = userManager;
        _signInManager = signInManager;
        _context = context;
        _questionBuilder = questionBuilder;
        _technicianQuestionBuilder = technicianQuestionBuilder;
        _emailSender = emailSender;
        _logger = logger;
    }
    [HttpGet]
    public IActionResult Register ()
    {
        return View();
    }
    [HttpPost]
    public async Task<IActionResult> Register (RegisterViewModel model)
    {
       if (!ModelState.IsValid)
       {
        return View (model);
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
       await _userManager.AddToRoleAsync(user, role);
       if (role == "Customer")
       {
        _context.Customers.Add(new Customer
        {
            UserId = user.Id,
            DateRegistered = DateTime.UtcNow,
            
        });
        
       }
       else if (role =="Technician")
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

        _logger.LogInformation("New {Role} registered: {Userid}", role, user.Id);
        var token = await _userManager.GenerateEmailConfirmationTokenAsync(user);
        var link = Url.Action("ConfirmEmail", "Account",
        new {userId = user.Id, token}, Request.Scheme);
         
         await _emailSender.SendAsync(
            user.Email!, 
            "Confirm your FindFix account",
            $"<p>Welcome to FindFix, {user.FullName}.</p>" +
            $"<p>Please confirm your email by clicking <a href=\"{link}\">this link</p>");

       
         TempData["Message"]= "Account created. check your email to confirm it before logging in.";

        return RedirectToAction ("Login");

    
        }
        catch (Exception ex)
        {
            // No commitAsync was reached, so the transaction is rolled back
            _logger.LogError(ex, "Registration failed for{Email}", model.Email);
             ModelState.AddModelError(string.Empty, "Registration failed, pease try again");
             return View(model);
        }
    }

    
    [HttpGet]
    public IActionResult Login()
    {
        return View();
    }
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
        if (!string.IsNullOrWhiteSpace(returnUrl) && Url.IsLocalUrl(returnUrl))
        {
            return Redirect (returnUrl);
        }
        if (await _userManager.IsInRoleAsync(user!, "Customer"))
        {
            return RedirectToAction("Index", "Customer");
        }
        else if (await _userManager.IsInRoleAsync(user!, "Technician"))
        {
          var technician = await _context.Technicians.FirstOrDefaultAsync(t => t.UserId == user!.Id);
          if (technician != null && !technician.IsProfileComplete)
          {
            return RedirectToAction("CompleteProfile", "Technician");
          }
            return RedirectToAction("Index", "Technician");
        }
         else if (await _userManager.IsInRoleAsync(user!, "Admin"))
        {
            return RedirectToAction("Index", "Admin");
        }
        return RedirectToAction("Index", "Home");
    }
      public async Task<IActionResult> Logout ()
      {
        await _signInManager.SignOutAsync();
        return RedirectToAction ("Index", "Home");
      }
      [HttpGet]
      public  IActionResult ForgotPassword()
    {
        return View();
    }
    [HttpPost]
    [ValidateAntiForgeryToken]
       public async Task< IActionResult > ForgotPassword(string email)
    {
        var user = await _userManager.FindByEmailAsync(email);
        // Don't reveal whether the account exists
        if (user == null)
        {
            return RedirectToAction("ForgotPasswordConfirmation");
        }
        if (await _userManager.IsLockedOutAsync(user))
        {
            TempData["Message"] ="Too many wrong answers, please try again in 30 minutes.";
            return RedirectToAction("ForgotPassword");
        }
        // The lock has ended, so start a fresh count
       if (await _userManager.GetAccessFailedCountAsync(user) >= 3)
       {
        await _userManager.ResetAccessFailedCountAsync(user);
       }
        List<SecurityQuestion>? questions = null;
        var customer = await _context.Customers.FirstOrDefaultAsync(c => c.UserId == user.Id);
        if (customer != null)
        {
            questions = await _questionBuilder.BuildAsync(customer);
        }
        else
        {
            var technician = await _context.Technicians.FirstOrDefaultAsync(c => c.UserId == user.Id);  
              if (technician != null)
        {
            questions = await _technicianQuestionBuilder.BuildAsync(technician);
        }
        }
        if (questions == null || questions.Count == 0)
        {
            return RedirectToAction("ForgotPasswordComfirmation");
        }

        // Store only what the server needs: the user, the questions, and the correct answer
        HttpContext.Session.SetString("ResetUserId", user.Id);
        HttpContext.Session.SetString("ResetQuestions", System.Text.Json.JsonSerializer.Serialize(questions));

        return RedirectToAction("AnswerQuestions");
    }
    public IActionResult ForgotPasswordConfirmation()
    {
        return View();
    }
    [HttpGet]
    public async Task < IActionResult > AnswerQuestions()
    {
        var json = HttpContext.Session.GetString("ResetQuestions");
        var userId =  HttpContext.Session.GetString("ResetUserId");
        if (json == null || userId == null)
        {
            return RedirectToAction("ForgotPassword");
        }
        var user = await _userManager.FindByIdAsync(userId);
        var failed = user == null ? 0 : await _userManager.GetAccessFailedCountAsync(user);
        var questions = System.Text.Json.JsonSerializer.Deserialize<List<SecurityQuestion>>(json) ?? new();
        ViewBag.AttemptsLeft = 3 - failed;
        return View(questions);
    }
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> AnswerQuestions(IFormCollection form)
    {
        var json = HttpContext.Session.GetString("ResetQuestions");
        var userId = HttpContext.Session.GetString("ResetUserId");
        if (json == null || userId==null)
        {
            return RedirectToAction("ForgotPassword");
        }
        var user = await _userManager.FindByIdAsync(userId);
        if (user == null)
        {
            return RedirectToAction("ForgotPassword");
        }
        if (await _userManager.IsLockedOutAsync(user))
        {
            HttpContext.Session.Clear();
            TempData["Message"]="This account has been temporary locked, please try agin after 30 minutes";
            return RedirectToAction("ForgotPassword");
        }
        var questions = System.Text.Json.JsonSerializer.Deserialize<List<SecurityQuestion>>(json) ?? new();
        // Count correct answers. Each radio group is named q0, q1, q2.......
        int correct = 0;
        for (int i = 0; i < questions.Count; i++)
        {
            var chosen = form["q" + i].ToString();
            if (chosen == questions[i].CorrectAnswer)
            {
                correct++;
            }
        }
        // Need 2 correct or every question if there are fewer than 2
        int needed= Math.Min(2, questions.Count);
        if (correct >= needed)
        {
            await _userManager.ResetAccessFailedCountAsync(user);
            HttpContext.Session.SetString("ResetVerified", "true");
            return RedirectToAction("ResetPassword");
        } 
        // wrong answers: identity counts them on the account
        await _userManager.AccessFailedAsync(user);
        if(await _userManager.IsLockedOutAsync(user))
        {
            HttpContext.Session.Clear();
              TempData["Message"] = "Too many wrong answers, please try again in 30 minutes";
            return RedirectToAction("ForgotPassword");
        }
        var attemptsLeft =  _userManager.Options.Lockout.MaxFailedAccessAttempts - await _userManager.GetAccessFailedCountAsync(user);
        ViewBag.AttemptsLeft =  attemptsLeft;
        ViewBag.Error = "Some answers were wrong. Try again ";
        return View (questions);
    }    
        [HttpGet]
        public IActionResult ResetPassword()
       {
           if (HttpContext.Session.GetString("ResetVerified") != "true")
           {
             return RedirectToAction("ForgotPassword");
           }
           return View();
       }
       [HttpPost]
       [ValidateAntiForgeryToken]
       public async Task<IActionResult> ResetPassword(string password, string confirmPassword)
    {
        if (HttpContext.Session.GetString("ResetVerified") != "true")
           {
             return RedirectToAction("ForgotPassword");
           }
           if (password != confirmPassword)
           {
             ViewBag.Error ="The message do not match";
             return View();
           }
           var userId = HttpContext.Session.GetString("ResetUserId");
           var user = await _userManager.FindByIdAsync(userId?? "");
           if (user == null)
           {
             return RedirectToAction ("ForgotPassword");
           }
        //    Identity handles the reset token, so this is a directpassword change
         var token = await _userManager.GeneratePasswordResetTokenAsync(user);
         var result = await _userManager.ResetPasswordAsync(user, token, password);
         if (!result.Succeeded)
         {
            ViewBag.Error = string.Join(" ", result.Errors.Select(e => e.Description));
            return View();
         }
        //  Clear the reset session so it can't be reused
        HttpContext.Session.Clear();
        TempData ["Message"] ="Your password has been changed, You can log in now";
        return RedirectToAction("Login");
 }
}