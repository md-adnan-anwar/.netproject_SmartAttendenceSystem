using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using SmartAttendance.Models;

namespace SmartAttendance.Controllers
{
    public class AccountController : Controller
    {
        private readonly UserManager<ApplicationUser> _userManager;
        private readonly SignInManager<ApplicationUser> _signInManager;

        public AccountController(
            UserManager<ApplicationUser> userManager,
            SignInManager<ApplicationUser> signInManager)
        {
            _userManager = userManager;
            _signInManager = signInManager;
        }

        // GET: /Account/Login
        [HttpGet]
        [AllowAnonymous]
        public IActionResult Login(string? returnUrl = null)
        {
            if (User.Identity?.IsAuthenticated == true)
            {
                return RedirectToRoleDashboard();
            }

            ViewData["ReturnUrl"] = returnUrl;
            return View();
        }

        // POST: /Account/Login
        [HttpPost]
        [AllowAnonymous]
        [ValidateAntiForgeryToken]
        [EnableRateLimiting("auth")]
        public async Task<IActionResult> Login(
            string email,
            string password,
            string? returnUrl = null)
        {
            ViewData["ReturnUrl"] = returnUrl;

            if (string.IsNullOrWhiteSpace(email) ||
                string.IsNullOrWhiteSpace(password))
            {
                ViewBag.Error = "Email and password are required.";
                return View();
            }

            string normalizedEmail = email.Trim();

            var result = await _signInManager.PasswordSignInAsync(
                normalizedEmail,
                password,
                isPersistent: false,
                lockoutOnFailure: true);

            if (result.IsLockedOut)
            {
                ViewBag.Error = "Account temporarily locked after multiple failed attempts. Please try again in 15 minutes.";
                return View();
            }

            if (result.Succeeded)
            {
                var user = await _userManager.FindByEmailAsync(normalizedEmail);

                if (user == null || !user.IsActive)
                {
                    await _signInManager.SignOutAsync();
                    ViewBag.Error = "Your account is deactivated. Please contact the administrator.";
                    return View();
                }

                if (!string.IsNullOrWhiteSpace(returnUrl) && Url.IsLocalUrl(returnUrl))
                {
                    return Redirect(returnUrl);
                }

                var roles = await _userManager.GetRolesAsync(user);

                if (roles.Contains("Admin"))
                {
                    return RedirectToAction("Index", "Admin");
                }

                if (roles.Contains("Faculty"))
                {
                    return RedirectToAction("Index", "Faculty");
                }

                if (roles.Contains("Student"))
                {
                    return RedirectToAction("Index", "Student");
                }

                await _signInManager.SignOutAsync();
                ViewBag.Error = "Your account does not have a valid role.";
                return View();
            }

            ViewBag.Error = "Invalid email or password.";
            return View();
        }

        // GET: /Account/StudentLogin
        [HttpGet]
        [AllowAnonymous]
        public IActionResult StudentLogin(string? returnUrl = null)
        {
            if (User.Identity?.IsAuthenticated == true)
            {
                if (User.IsInRole("Student"))
                {
                    if (!string.IsNullOrWhiteSpace(returnUrl) && Url.IsLocalUrl(returnUrl))
                    {
                        return Redirect(returnUrl);
                    }

                    return RedirectToAction("Waiting", "Student");
                }

                return RedirectToRoleDashboard();
            }

            ViewData["ReturnUrl"] = returnUrl;
            return View();
        }

        // POST: /Account/StudentLogin
        [HttpPost]
        [AllowAnonymous]
        [ValidateAntiForgeryToken]
        [EnableRateLimiting("auth")]
        public async Task<IActionResult> StudentLogin(
            string identifier,
            string password,
            string? returnUrl = null)
        {
            ViewData["ReturnUrl"] = returnUrl;

            if (string.IsNullOrWhiteSpace(identifier) || string.IsNullOrWhiteSpace(password))
            {
                ViewBag.Error = "Enrollment Number / Email and password are required.";
                return View();
            }

            string trimmedIdentifier = identifier.Trim();

            var user = await _userManager.Users
                .FirstOrDefaultAsync(u =>
                    u.EnrollmentNumber != null &&
                    u.EnrollmentNumber.ToLower() == trimmedIdentifier.ToLower());

            if (user == null)
            {
                user = await _userManager.FindByEmailAsync(trimmedIdentifier);
            }

            if (user == null)
            {
                ViewBag.Error = "Invalid Enrollment Number / Email or password.";
                return View();
            }

            // Verify password first so role or active status is not leaked before authentication.
            var result = await _signInManager.PasswordSignInAsync(
                user,
                password,
                isPersistent: false,
                lockoutOnFailure: true);

            if (result.IsLockedOut)
            {
                ViewBag.Error = "Account temporarily locked after multiple failed attempts. Please try again in 15 minutes.";
                return View();
            }

            if (result.Succeeded)
            {
                if (!await _userManager.IsInRoleAsync(user, "Student"))
                {
                    await _signInManager.SignOutAsync();
                    ViewBag.Error = "Only Student accounts can sign in from the Student Login page.";
                    return View();
                }

                if (!user.IsActive)
                {
                    await _signInManager.SignOutAsync();
                    ViewBag.Error = "Your student account is deactivated. Please contact the administrator.";
                    return View();
                }

                if (!string.IsNullOrWhiteSpace(returnUrl) && Url.IsLocalUrl(returnUrl))
                {
                    return Redirect(returnUrl);
                }

                return RedirectToAction("Waiting", "Student");
            }

            ViewBag.Error = "Invalid Enrollment Number / Email or password.";
            return View();
        }

        // GET: /Account/Register
        [HttpGet]
        [AllowAnonymous]
        public IActionResult Register()
        {
            if (User.Identity?.IsAuthenticated == true)
            {
                return RedirectToRoleDashboard();
            }

            return View();
        }

        // POST: /Account/Register
        [HttpPost]
        [AllowAnonymous]
        [ValidateAntiForgeryToken]
        [EnableRateLimiting("auth")]
        public async Task<IActionResult> Register(
            string fullName,
            string email,
            string password,
            string confirmPassword)
        {
            if (string.IsNullOrWhiteSpace(fullName) ||
                string.IsNullOrWhiteSpace(email) ||
                string.IsNullOrWhiteSpace(password) ||
                string.IsNullOrWhiteSpace(confirmPassword))
            {
                ViewBag.Error = "All fields are required.";
                return View();
            }

            fullName = fullName.Trim();
            email = email.Trim();

            if (fullName.Length > 100 || !new EmailAddressAttribute().IsValid(email))
            {
                ViewBag.Error = "Please enter a valid full name (max 100 chars) and email address.";
                return View();
            }

            if (password != confirmPassword)
            {
                ViewBag.Error = "Passwords do not match.";
                return View();
            }

            var existingUser = await _userManager.FindByEmailAsync(email);
            if (existingUser != null)
            {
                ViewBag.Error = "This email is already registered.";
                return View();
            }

            // Public registration ALWAYS assigns Student role on the server.
            var user = new ApplicationUser
            {
                FullName = fullName,
                UserName = email,
                Email = email,
                IsActive = true
            };

            var result = await _userManager.CreateAsync(user, password);

            if (result.Succeeded)
            {
                var roleResult = await _userManager.AddToRoleAsync(user, "Student");

                if (!roleResult.Succeeded)
                {
                    await _userManager.DeleteAsync(user);
                    ViewBag.Error = "Student registration failed. Please try again.";
                    return View();
                }

                TempData["Success"] = "Student account created successfully! You can now sign in.";
                return RedirectToAction("Login");
            }

            ViewBag.Error = string.Join(" ", result.Errors.Select(error => error.Description));
            return View();
        }

        // POST: /Account/Logout
        [HttpPost]
        [Authorize]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Logout()
        {
            await _signInManager.SignOutAsync();
            TempData["Success"] = "You have been logged out securely.";
            return RedirectToAction("Login");
        }

        // GET: /Account/AccessDenied
        [HttpGet]
        [AllowAnonymous]
        public IActionResult AccessDenied()
        {
            return View();
        }

        private IActionResult RedirectToRoleDashboard()
        {
            if (User.IsInRole("Admin"))
            {
                return RedirectToAction("Index", "Admin");
            }

            if (User.IsInRole("Faculty"))
            {
                return RedirectToAction("Index", "Faculty");
            }

            if (User.IsInRole("Student"))
            {
                return RedirectToAction("Index", "Student");
            }

            return RedirectToAction("Index", "Home");
        }
    }
}
