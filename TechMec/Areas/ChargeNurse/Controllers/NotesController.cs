using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using TechMec.Data;
using TechMec.Models;

namespace TechMec.Area.ChargeNurse.Controllers
{
    [Area("ChargeNurse")]
    [Authorize(Roles = "ChargeNurse,SystemAdmin")]
    public class NotesController : Controller
    {
        private readonly ApplicationDbContext _context;
        private readonly UserManager<ApplicationUser> _userManager;

        public NotesController(ApplicationDbContext context, UserManager<ApplicationUser> userManager)
        {
            _context = context;
            _userManager = userManager;
        }

        // GET: /ChargeNurse/Notes
        public async Task<IActionResult> Index()
        {
            var notes = await _context.Notes
                .Include(n => n.Patient)
                .OrderByDescending(n => n.CreatedAt)
                .ToListAsync();
            return View(notes);
        }

        // GET: /ChargeNurse/Notes/Create
        [HttpGet]
        public async Task<IActionResult> Create()
        {
            var patients = await _context.Patients
                .Select(p => new {
                    p.PatientId,
                    Display = p.FirstName + " " + p.LastName + " (Room " + p.RoomNumber + ")"
                })
                .ToListAsync();

            ViewBag.Patients = new SelectList(patients, "PatientId", "Display");
            return View();
        }

        // POST: /ChargeNurse/Notes/Create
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
                return RedirectToAction(nameof(Index)); // Redirect to the new list page
            }

            var patients = await _context.Patients
                .Select(p => new {
                    p.PatientId,
                    Display = p.FirstName + " " + p.LastName + " (Room " + p.RoomNumber + ")"
                })
                .ToListAsync();
            ViewBag.Patients = new SelectList(patients, "PatientId", "Display", note.PatientId);

            return View(note);
        }
    }
}