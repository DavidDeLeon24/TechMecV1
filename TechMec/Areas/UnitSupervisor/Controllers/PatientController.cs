using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using TechMec.Data;
using TechMec.Models;

namespace TechMec.Area.UnitSupervisor.Controllers
{
    [Area("UnitSupervisor")]
    [Authorize(Roles = "UnitSupervisor,SystemAdmin")]
    public class PatientController : Controller
    {
        private readonly ApplicationDbContext _context;
        private readonly UserManager<ApplicationUser> _userManager;

        public PatientController(ApplicationDbContext context, UserManager<ApplicationUser> userManager)
        {
            _context = context;
            _userManager = userManager;
        }

        public async Task<IActionResult> Index()
        {
            return View(await _context.Patients.ToListAsync());
        }

        // GET: /UnitSupervisor/Patient/Details/5
        public async Task<IActionResult> Details(int? id)
        {
            if (id == null) return NotFound();

            var patient = await _context.Patients.FindAsync(id);
            if (patient == null) return NotFound();

            return View(patient);
        }

        public IActionResult Create() => View();

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(Patient patient)
        {
            if (ModelState.IsValid)
            {
                _context.Patients.Add(patient);
                await _context.SaveChangesAsync();

                // --- AUDIT LOG ---
                var currentUser = await _userManager.GetUserAsync(User);
                if (currentUser != null)
                {
                    _context.AuditLogs.Add(new AuditLog
                    {
                        UserId = currentUser.Id,
                        UserName = currentUser.FullName,
                        Action = $"Admitted Patient: {patient.FirstName} {patient.LastName}",
                        EntityType = "Patient",
                        EntityId = patient.PatientId.ToString(),
                        Timestamp = DateTime.UtcNow
                    });
                    await _context.SaveChangesAsync();
                }
                // -----------------

                TempData["Success"] = "Patient admitted successfully.";
                return RedirectToAction(nameof(Index));
            }
            return View(patient);
        }

        public async Task<IActionResult> Edit(int? id)
        {
            if (id == null) return NotFound();
            var patient = await _context.Patients.FindAsync(id);
            if (patient == null) return NotFound();
            return View(patient);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(int id, Patient patient)
        {
            if (id != patient.PatientId) return NotFound();

            if (ModelState.IsValid)
            {
                _context.Update(patient);
                await _context.SaveChangesAsync();

                // --- AUDIT LOG ---
                var currentUser = await _userManager.GetUserAsync(User);
                if (currentUser != null)
                {
                    _context.AuditLogs.Add(new AuditLog
                    {
                        UserId = currentUser.Id,
                        UserName = currentUser.FullName,
                        Action = $"Updated Patient Record: {patient.FirstName} {patient.LastName} (Status: {patient.Status})",
                        EntityType = "Patient",
                        EntityId = patient.PatientId.ToString(),
                        Timestamp = DateTime.UtcNow
                    });
                    await _context.SaveChangesAsync();
                }
                // -----------------

                TempData["Success"] = "Patient updated successfully.";
                return RedirectToAction(nameof(Index));
            }
            return View(patient);
        }

        // GET: /UnitSupervisor/Patient/Delete/5
        public async Task<IActionResult> Delete(int? id)
        {
            if (id == null) return NotFound();

            var patient = await _context.Patients.FindAsync(id);
            if (patient == null) return NotFound();

            return View(patient);
        }

        [HttpPost, ActionName("Delete")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DeleteConfirmed(int id)
        {
            var patient = await _context.Patients.FindAsync(id);
            if (patient != null)
            {
                _context.Patients.Remove(patient);
                await _context.SaveChangesAsync();

                // --- AUDIT LOG ---
                var currentUser = await _userManager.GetUserAsync(User);
                if (currentUser != null)
                {
                    _context.AuditLogs.Add(new AuditLog
                    {
                        UserId = currentUser.Id,
                        UserName = currentUser.FullName,
                        Action = $"Deleted Patient: {patient.FirstName} {patient.LastName}",
                        EntityType = "Patient",
                        EntityId = id.ToString(),
                        Timestamp = DateTime.UtcNow
                    });
                    await _context.SaveChangesAsync();
                }
                // -----------------

                TempData["Success"] = "Patient deleted successfully.";
            }
            return RedirectToAction(nameof(Index));
        }
    }
}