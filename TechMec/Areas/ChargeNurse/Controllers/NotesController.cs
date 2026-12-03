using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using TechMec.Data;
using TechMec.Models;

namespace TechMec.Area.ChargeNurse.Controllers
{
    [Area("ChargeNurse")]
    [Authorize(Roles = "ChargeNurse,SystemAdmin")]
    public class NotesController : Controller
    {
        private readonly ApplicationDbContext _context;
        private readonly UserManager<ApplicationUser> _userManager; // ADDED

        public NotesController(ApplicationDbContext context, UserManager<ApplicationUser> userManager)
        {
            _context = context;
            _userManager = userManager;
        }

        [HttpGet]
        public IActionResult Create()
        {
            return View();
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(Note note)
        {
            ModelState.Remove("Patient");

            if (ModelState.IsValid)
            {
                note.CreatedAt = DateTime.UtcNow;
                _context.Notes.Add(note);
                await _context.SaveChangesAsync();

                // --- AUDIT LOG ---
                var currentUser = await _userManager.GetUserAsync(User);
                if (currentUser != null)
                {
                    _context.AuditLogs.Add(new AuditLog
                    {
                        UserId = currentUser.Id,
                        UserName = currentUser.FullName,
                        Action = $"Added Clinical Note for Patient ID: {note.PatientId}",
                        EntityType = "Note",
                        EntityId = note.NoteId.ToString(),
                        Timestamp = DateTime.UtcNow
                    });
                    await _context.SaveChangesAsync();
                }
                // -----------------

                TempData["Success"] = "Note saved successfully.";
                return RedirectToAction("Index", "Dashboard");
            }
            return View(note);
        }
    }
}