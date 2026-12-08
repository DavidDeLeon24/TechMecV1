using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using TechMec.Models;
using TechMec.ViewModels;
using TechMec.Services; // Import the service

namespace TechMec.Controllers
{
    public class AccountController : Controller
    {
        private readonly SignInManager<ApplicationUser> _signInManager;
        private readonly UserManager<ApplicationUser> _userManager;
        private readonly IEmailService _emailService; // ADDED

        public AccountController(
            SignInManager<ApplicationUser> signInManager,
            UserManager<ApplicationUser> userManager,
            IEmailService emailService) // ADDED
        {
            _signInManager = signInManager;
            _userManager = userManager;
            _emailService = emailService;
        }

        [HttpGet]
        public IActionResult Login() => View();

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Login(LoginViewModel model)
        {
            if (!ModelState.IsValid) return View(model);

            var user = await _userManager.FindByNameAsync(model.Email);
            if (user == null)
            {
                ModelState.AddModelError("", "Invalid Employee ID or password");
                return View(model);
            }
            if (!user.IsActive)
            {
                ModelState.AddModelError("", "This account has been deactivated. Contact Admin.");
                return View(model);
            }

            var result = await _signInManager.PasswordSignInAsync(user, model.Password, model.RememberMe, lockoutOnFailure: true);

            if (result.Succeeded)
            {
                // ADDED: Store the FullName in the login cookie so the UI can display it
                await _userManager.AddClaimAsync(user, new System.Security.Claims.Claim("FullName", user.FullName));
                await _signInManager.RefreshSignInAsync(user);

                if (await _userManager.IsInRoleAsync(user, "SystemAdmin"))
                    return RedirectToAction("Index", "Dashboard", new { area = "SystemAdmin" });

                return RedirectToAction("Dashboard", "Home");
            }

            if (result.IsLockedOut)
                ModelState.AddModelError("", "Account locked. Try again in 15 minutes.");
            else
                ModelState.AddModelError("", "Invalid Employee ID or password");

            return View(model);
        }

        [HttpPost]
        [Authorize]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Logout()
        {
            await _signInManager.SignOutAsync();
            return RedirectToAction("Login");
        }

        // ==========================================
        // FORGOT PASSWORD (REAL EMAIL VERSION)
        // ==========================================

        [HttpGet]
        [AllowAnonymous]
        public IActionResult ForgotPassword() => View();

        [HttpPost]
        [AllowAnonymous]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ForgotPassword(ForgotPasswordViewModel model)
        {
            if (ModelState.IsValid)
            {
                var user = await _userManager.FindByEmailAsync(model.Email);
                if (user != null && user.IsActive)
                {
                    // Generate reset token
                    var token = await _userManager.GeneratePasswordResetTokenAsync(user);

                    // Generate the reset link
                    var resetLink = Url.Action("ResetPassword", "Account",
                        new { email = user.Email, token = token },
                        protocol: HttpContext.Request.Scheme);

                    // CREATE THE EMAIL BODY
                    string subject = "TechMec - Password Reset Request";
                    string message = $@"
                        <h2>Password Reset</h2>
                        <p>Hello {user.FullName},</p>
                        <p>We received a request to reset your TechMec password.</p>
                        <p>Click the link below to create a new password:</p>
                        <p><a href='{resetLink}' style='background-color:#0d6efd;color:white;padding:10px 20px;text-decoration:none;border-radius:5px;'>Reset Password</a></p>
                        <p>If you did not request this, please ignore this email.</p>
                        <br/>
                        <p>Thank you,<br/>TechMec Support Team</p>";

                    // SEND THE EMAIL
                    await _emailService.SendEmailAsync(user.Email, subject, message);
                }

                // Always redirect to confirmation to prevent email enumeration
                return RedirectToAction("ForgotPasswordConfirmation");
            }
            return View(model);
        }

        [HttpGet]
        [AllowAnonymous]
        public IActionResult ForgotPasswordConfirmation() => View();

        [HttpGet]
        [AllowAnonymous]
        public IActionResult ResetPassword(string email, string token)
        {
            if (email == null || token == null)
                return BadRequest("A valid email and token are required.");
            var model = new ResetPasswordViewModel { Email = email, Token = token };
            return View(model);
        }

        [HttpPost]
        [AllowAnonymous]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ResetPassword(ResetPasswordViewModel model)
        {
            if (!ModelState.IsValid) return View(model);
            var user = await _userManager.FindByEmailAsync(model.Email);
            if (user == null)
                return RedirectToAction("ResetPasswordConfirmation");

            var result = await _userManager.ResetPasswordAsync(user, model.Token, model.Password);
            if (result.Succeeded)
                return RedirectToAction("ResetPasswordConfirmation");

            foreach (var error in result.Errors)
                ModelState.AddModelError("", error.Description);

            return View(model);
        }

        [HttpGet]
        [AllowAnonymous]
        public IActionResult ResetPasswordConfirmation() => View();
    }
}