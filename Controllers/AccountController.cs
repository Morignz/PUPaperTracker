using System.Collections.Concurrent;
using System.Security.Cryptography;
using System.Text;
using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using PUPaperTracker.Data;
using PUPaperTracker.Helpers;
using PUPaperTracker.Models;
using PUPaperTracker.Services;

namespace PUPaperTracker.Controllers;

public class AccountController : Controller
{
    private const int MaxFailedAttempts = 5;
    private const int ResetLinkMinutes = 30;
    private static readonly TimeSpan LockoutDuration = TimeSpan.FromHours(1);

    // Wrong-password counters for ID numbers that do not exist. They behave exactly like real
    // accounts, so the login page never reveals which ID numbers exist. Kept in memory only.
    private static readonly ConcurrentDictionary<string, (int Count, DateTime? LockEnd)> UnknownIds = new();

    private readonly AppDbContext _db;
    private readonly EmailService _email;
    private readonly IHostEnvironment _env;
    private readonly ILogger<AccountController> _logger;

    public AccountController(AppDbContext db, EmailService email, IHostEnvironment env, ILogger<AccountController> logger)
    {
        _db = db;
        _email = email;
        _env = env;
        _logger = logger;
    }

    [HttpGet]
    public IActionResult Login() => View();

    // Accounts are created by the admin, so there is no public registration.
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Login(LoginViewModel model)
    {
        if (!ModelState.IsValid) return View(model);

        var idNumber = IdNumberRules.Normalize(model.IdNumber);
        var user = await _db.Users.FirstOrDefaultAsync(u => u.IdNumber == idNumber && !u.IsDeleted);
        var now = DateTime.Now;

        // A locked account cannot even try a password
        DateTime? lockedUntil = user != null
            ? user.LockoutEnd
            : (UnknownIds.TryGetValue(idNumber, out var ghost) ? ghost.LockEnd : null);
        if (lockedUntil is DateTime until && until > now)
            return LockedOut(until);

        if (user == null || !PasswordHelper.Verify(user.PasswordHash, model.Password))
        {
            int failures;
            DateTime? newLockEnd = null;

            if (user != null)
            {
                failures = ++user.FailedLoginCount;
                if (failures >= MaxFailedAttempts)
                {
                    newLockEnd = now.Add(LockoutDuration);
                    user.LockoutEnd = newLockEnd;
                    user.FailedLoginCount = 0;
                }
                await _db.SaveChangesAsync();
            }
            else
            {
                var state = RecordUnknownFailure(idNumber, now);
                failures = state.Count;
                newLockEnd = state.LockEnd;
            }

            if (newLockEnd is DateTime lockUntil)
                return LockedOut(lockUntil);

            var left = MaxFailedAttempts - failures;
            return LoginFailed($"Invalid credentials. You have {left} attempt{(left == 1 ? "" : "s")} remaining.");
        }

        // Correct password: clear the failed-attempt counter
        if (user.FailedLoginCount != 0 || user.LockoutEnd != null)
        {
            user.FailedLoginCount = 0;
            user.LockoutEnd = null;
            await _db.SaveChangesAsync();
        }

        await SignInUser(user);

        if (user.MustChangePassword)
            return RedirectToAction(nameof(ChangePassword));

        return RedirectToAction("Index", "Home");
    }

    private IActionResult LockedOut(DateTime until) =>
        LoginFailed($"Too many failed attempts. This account is locked until {until:MMM d, h:mm tt}. Ask the department admin if you need help sooner.");

    // Shows the login page again with an error and with BOTH the ID number and the password emptied
    private IActionResult LoginFailed(string message)
    {
        ModelState.Clear();
        ViewBag.LoginError = message;   // shown in a red box on the login page
        return View(new LoginViewModel());
    }

    private static (int Count, DateTime? LockEnd) RecordUnknownFailure(string id, DateTime now)
    {
        if (UnknownIds.Count > 10_000) UnknownIds.Clear();   // keeps memory bounded

        DateTime? none = null;
        return UnknownIds.AddOrUpdate(id,
            _ => (1, none),
            (_, old) =>
            {
                if (old.LockEnd > now) return old;
                var count = (old.LockEnd != null ? 0 : old.Count) + 1;   // an expired lock starts over
                return count >= MaxFailedAttempts ? (0, (DateTime?)now.Add(LockoutDuration)) : (count, none);
            });
    }

    // ---------- Forgot password (its own page, opened from the login page) ----------
    [HttpGet]
    public IActionResult ForgotPassword() => View(new ForgotPasswordViewModel());

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> ForgotPassword(ForgotPasswordViewModel model)
    {
        if (!ModelState.IsValid) return View(model);

        // The email must belong to an existing account before anything is done
        var address = model.Email.Trim().ToLowerInvariant();
        var user = await _db.Users.FirstOrDefaultAsync(u => u.Email == address && !u.IsDeleted);
        if (user == null)
        {
            ViewBag.ForgotError = "No account uses this email address. Check the spelling, or ask the department admin.";
            return View(model);
        }

        if (!_email.IsConfigured && !_env.IsDevelopment())
        {
            ViewBag.ForgotError = "Email sending is not set up on this server yet. Ask the department admin to reset your password.";
            return View(model);
        }

        // A random one-time token: the email gets the token, the database only gets its hash
        var token = Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
        user.PasswordResetTokenHash = HashToken(token);
        user.PasswordResetExpires = DateTime.Now.AddMinutes(ResetLinkMinutes);
        await _db.SaveChangesAsync();

        var link = Url.Action(nameof(ResetPassword), "Account", new { email = address, token }, Request.Scheme)!;
        var body = $"Hello {user.FullName},\n\n" +
                   "We received a request to reset your PUPaperTracker password. " +
                   $"Open this link to choose a new password (it works for {ResetLinkMinutes} minutes):\n\n{link}\n\n" +
                   "If you did not ask for this, you can ignore this email and your password stays the same.";

        var sent = await _email.SendAsync(user.Email, "PUPaperTracker password reset", body);
        if (!sent)
        {
            if (!_env.IsDevelopment())
            {
                ViewBag.ForgotError = "The email could not be sent. Try again later, or ask the department admin to reset your password.";
                return View(model);
            }
            _logger.LogWarning("Password reset link for {Email}: {Link}", address, link);
        }

        TempData["Success"] = sent
            ? $"A reset link was sent to {user.Email}. The link works for {ResetLinkMinutes} minutes."
            : "The email could not be sent, so (development mode) the reset link was printed in the terminal window that runs the app.";
        return RedirectToAction(nameof(Login));
    }

    [HttpGet]
    public async Task<IActionResult> ResetPassword(string? email, string? token)
    {
        if (await FindResetUserAsync(email, token) == null)
        {
            ViewBag.Invalid = true;
            return View(new ResetPasswordViewModel());
        }
        return View(new ResetPasswordViewModel { Email = email!, Token = token! });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> ResetPassword(ResetPasswordViewModel model)
    {
        if (!ModelState.IsValid) return View(model);

        var user = await FindResetUserAsync(model.Email, model.Token);
        if (user == null)
        {
            ViewBag.Invalid = true;
            return View(new ResetPasswordViewModel());
        }

        user.PasswordHash = PasswordHelper.Hash(model.NewPassword);
        user.MustChangePassword = false;          // they chose this password themselves
        user.PasswordResetTokenHash = null;       // the link works only once
        user.PasswordResetExpires = null;
        user.FailedLoginCount = 0;                // a reset also lifts any lockout
        user.LockoutEnd = null;
        await _db.SaveChangesAsync();

        TempData["Success"] = "Your password was changed. You can log in now.";
        return RedirectToAction(nameof(Login));
    }

    // The account that owns a valid, unexpired reset link (or null)
    private async Task<User?> FindResetUserAsync(string? email, string? token)
    {
        if (string.IsNullOrWhiteSpace(email) || string.IsNullOrWhiteSpace(token)) return null;

        var address = email.Trim().ToLowerInvariant();
        var user = await _db.Users.FirstOrDefaultAsync(u => u.Email == address && !u.IsDeleted);
        if (user?.PasswordResetTokenHash == null || user.PasswordResetExpires == null
            || user.PasswordResetExpires < DateTime.Now)
            return null;

        var expected = Encoding.UTF8.GetBytes(user.PasswordResetTokenHash);
        var actual = Encoding.UTF8.GetBytes(HashToken(token));
        return CryptographicOperations.FixedTimeEquals(expected, actual) ? user : null;
    }

    private static string HashToken(string token) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(token)));

    [Authorize, HttpGet]
    public IActionResult ChangePassword() => View(new ChangePasswordViewModel());

    [Authorize, HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> ChangePassword(ChangePasswordViewModel model)
    {
        if (!ModelState.IsValid) return View(model);

        var user = await _db.Users.FindAsync(User.GetUserId());
        if (user == null) return NotFound();

        if (!PasswordHelper.Verify(user.PasswordHash, model.CurrentPassword))
        {
            ModelState.AddModelError(nameof(model.CurrentPassword), "Current password is incorrect.");
            return View(model);
        }

        if (model.CurrentPassword == model.NewPassword)
        {
            ModelState.AddModelError(nameof(model.NewPassword), "Choose a password different from the current one.");
            return View(model);
        }

        user.PasswordHash = PasswordHelper.Hash(model.NewPassword);
        user.MustChangePassword = false;
        await _db.SaveChangesAsync();

        await SignInUser(user);   // refresh the login cookie so the "must change" flag is gone
        TempData["Success"] = "Your password was changed.";
        return RedirectToAction("Index", "Home");
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Logout()
    {
        await HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
        return RedirectToAction("Index", "Home");
    }

    public IActionResult Denied() => View();

    // Stores id, name, role (and the "must change password" flag) inside the login cookie
    private async Task SignInUser(User user)
    {
        var claims = new List<Claim>
        {
            new(ClaimTypes.NameIdentifier, user.Id.ToString()),
            new(ClaimTypes.Name, user.FullName),
            new(ClaimTypes.Role, user.Role.ToString()),
            new("run", AppRun.Id)   // ties this login to the current run of the app
        };
        if (user.MustChangePassword)
            claims.Add(new Claim("MustChangePassword", "true"));

        var identity = new ClaimsIdentity(claims, CookieAuthenticationDefaults.AuthenticationScheme);
        await HttpContext.SignInAsync(CookieAuthenticationDefaults.AuthenticationScheme, new ClaimsPrincipal(identity));
    }
}
