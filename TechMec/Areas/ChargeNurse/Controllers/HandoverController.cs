using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using TechMec.Data;
using TechMec.Models;

namespace TechMec.Area.ChargeNurse.Controllers
{
    [Area("ChargeNurse")]
    [Authorize(Roles = "ChargeNurse,SystemAdmin")] // Secure the area
    public class HandoverController : Controller
    {
        private readonly ApplicationDbContext _context;
        private readonly UserManager<ApplicationUser> _userManager; // ADDED FOR SECURITY & AUDIT

        public HandoverController(ApplicationDbContext context, UserManager<ApplicationUser> userManager)
        {
            _context = context;
            _userManager = userManager;
        }

        // GET: /ChargeNurse/Handover
        public async Task<IActionResult> Index()
        {
            var userId = _userManager.GetUserId(User); // Get the logged-in user's ID

            var query = _context.Handovers
                .Include(h => h.Patient)
                .Include(h => h.FromUser)
                .Include(h => h.ToUser)
                .AsQueryable();

            // SECURITY CHECK: If the user is a Charge Nurse (or Floor Nurse), filter the list
            // They should ONLY see handovers where they are the sender or the receiver.
            if (User.IsInRole("ChargeNurse") || User.IsInRole("FloorNurse"))
            {
                query = query.Where(h => h.FromUserId == userId || h.ToUserId == userId);
            }
            // Note: If User.IsInRole("UnitSupervisor") or "SystemAdmin", they skip the filter and see all.

            var handovers = await query.OrderByDescending(h => h.HandoverTime).ToListAsync();

            return View(handovers);
        }

        // GET: /ChargeNurse/Handover/Details/5
        public async Task<IActionResult> Details(int? id)
        {
            if (id == null) return NotFound();

            var userId = _userManager.GetUserId(User);

            var handover = await _context.Handovers
                .Include(h => h.Patient)
                .Include(h => h.FromUser)
                .Include(h => h.ToUser)
                .FirstOrDefaultAsync(m => m.HandoverId == id);

            if (handover == null) return NotFound();

            // SECURITY CHECK: If they are a regular nurse, ensure they are part of this handover
            if ((User.IsInRole("ChargeNurse") || User.IsInRole("FloorNurse"))
                && handover.FromUserId != userId && handover.ToUserId != userId)
            {
                return Forbid(); // Returns a 403 Access Denied
            }

            // FETCH THE TASKS FOR THIS HANDOVER
            var tasks = await _context.TaskItems
                .Where(t => t.HandoverId == id)
                .ToListAsync();

            ViewBag.Tasks = tasks; // Pass them to the view

            return View(handover);
        }

        // GET: /ChargeNurse/Handover/Create
        // (Keeping this in case you add the Create feature to Charge Nurse later)
        [HttpGet]
        public async Task<IActionResult> Create()
        {
            var patients = await _context.Patients
                .OrderBy(p => p.FirstName)
                .Select(p => new { p.PatientId, Name = p.FirstName + " " + p.LastName })
                .ToListAsync();

            ViewBag.PatientId = new Microsoft.AspNetCore.Mvc.Rendering.SelectList(patients, "PatientId", "Name");
            return View();
        }

        // POST: /ChargeNurse/Handover/Create
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(Handover handover)
        {
            ModelState.Remove("Patient");
            ModelState.Remove("FromUser");
            ModelState.Remove("ToUser");

            if (ModelState.IsValid)
            {
                // Automatically set the FromUser to the currently logged in nurse
                var currentUser = await _userManager.GetUserAsync(User);
                if (currentUser != null)
                {
                    handover.FromUserId = currentUser.Id;
                }

                handover.HandoverTime = DateTime.UtcNow;

                _context.Handovers.Add(handover);
                await _context.SaveChangesAsync();

                // --- AUDIT LOG ---
                if (currentUser != null)
                {
                    _context.AuditLogs.Add(new AuditLog
                    {
                        UserId = currentUser.Id,
                        UserName = currentUser.FullName,
                        Action = "Created Handover",
                        EntityType = "Handover",
                        EntityId = handover.HandoverId.ToString(),
                        Timestamp = DateTime.UtcNow
                    });
                    await _context.SaveChangesAsync();
                }
                // -----------------

                TempData["Success"] = "Handover created successfully!";
                return RedirectToAction(nameof(Index));
            }

            // If validation fails, reload patients
            var patients = await _context.Patients
                .OrderBy(p => p.FirstName)
                .Select(p => new { p.PatientId, Name = p.FirstName + " " + p.LastName })
                .ToListAsync();
            ViewBag.PatientId = new Microsoft.AspNetCore.Mvc.Rendering.SelectList(patients, "PatientId", "Name");

            return View(handover);
        }
    }
}