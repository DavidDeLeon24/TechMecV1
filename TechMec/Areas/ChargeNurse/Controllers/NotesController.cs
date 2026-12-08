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
            var userId = _userManager.GetUserId(User);

            // SECURITY: Base query
            var query = _context.Notes
                .Include(n => n.Patient)
                .AsQueryable();

            // SECURITY CHECK: If a Charge Nurse, only show notes for patients they have 
            // an active handover with.
            if (User.IsInRole("ChargeNurse") || User.IsInRole("FloorNurse"))
            {
                query = query.Where(n => _context.Handovers.Any(h =>
                    h.PatientId == n.PatientId &&
                    (h.FromUserId == userId || h.ToUserId == userId)));
            }

            var notes = await query.OrderByDescending(n => n.CreatedAt).ToListAsync();
            return View(notes);
        }

        // GET: /ChargeNurse/Notes/Create
        [HttpGet]
        public async Task<IActionResult> Create(int? patientId)
        {
            var userId = _userManager.GetUserId(User);

            // SECURITY: Only load patients that the nurse currently has a handover for
            var query = _context.Patients.AsQueryable();

            if (User.IsInRole("ChargeNurse") || User.IsInRole("FloorNurse"))
            {
                query = query.Where(p => _context.Handovers.Any(h =>
                    h.PatientId == p.PatientId &&
                    (h.FromUserId == userId || h.ToUserId == userId)));
            }

            var patients = await query
                .Select(p => new {
                    p.PatientId,
                    Display = p.FirstName + " " + p.LastName + " (Room " + p.RoomNumber + ")"
                })
                .ToListAsync();

            // If patientId was passed in (e.g., from the Handover Details page), preselect it
            ViewBag.Patients = new SelectList(patients, "PatientId", "Display", patientId);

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
                var currentUser = await _userManager.GetUserAsync(User);

                note.CreatedAt = DateTime.UtcNow;

                // NEW: Automatically record who wrote the note
                if (currentUser != null)
                {
                    note.AuthorId = currentUser.Id;
                }

                _context.Notes.Add(note);
                await _context.SaveChangesAsync();

                // --- AUDIT LOG ---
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
                return RedirectToAction(nameof(Index));
            }

            // If validation fails, reload the dropdown using the same security rules
            var userId = _userManager.GetUserId(User);
            var patients = await _context.Patients
                .Where(p => _context.Handovers.Any(h =>
                    h.PatientId == p.PatientId &&
                    (h.FromUserId == userId || h.ToUserId == userId)))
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