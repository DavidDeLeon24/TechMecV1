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
    public class TaskController : Controller
    {
        private readonly ApplicationDbContext _context;
        private readonly UserManager<ApplicationUser> _userManager;

        public TaskController(ApplicationDbContext context, UserManager<ApplicationUser> userManager)
        {
            _context = context;
            _userManager = userManager;
        }

        // GET: /ChargeNurse/Task
        public async Task<IActionResult> Index()
        {
            var userId = _userManager.GetUserId(User);

            // SECURITY: Start with a base query including Handover and Patient
            var query = _context.TaskItems
                .Include(t => t.Handover)
                .ThenInclude(h => h.Patient)
                .AsQueryable();

            // SECURITY CHECK: If a Charge Nurse, only show tasks for handovers they are part of
            if (User.IsInRole("ChargeNurse") || User.IsInRole("FloorNurse"))
            {
                query = query.Where(t => t.Handover.FromUserId == userId || t.Handover.ToUserId == userId);
            }

            // Show pending tasks first, then completed tasks
            var tasks = await query
                .OrderBy(t => t.IsCompleted)
                .ThenByDescending(t => t.Handover.HandoverTime)
                .ToListAsync();

            return View(tasks);
        }

        // GET: /ChargeNurse/Task/Create
        public async Task<IActionResult> Create()
        {
            var userId = _userManager.GetUserId(User);

            // SECURITY: Only allow creating tasks for handovers you are involved in
            var query = _context.Handovers
                .Include(h => h.Patient)
                .AsQueryable();

            if (User.IsInRole("ChargeNurse") || User.IsInRole("FloorNurse"))
            {
                query = query.Where(h => h.FromUserId == userId || h.ToUserId == userId);
            }

            var handovers = await query
                .Select(h => new {
                    h.HandoverId,
                    Display = "Handover #" + h.HandoverId + " - Patient: " + h.Patient.FirstName + " " + h.Patient.LastName
                })
                .ToListAsync();

            ViewBag.HandoverId = new SelectList(handovers, "HandoverId", "Display");
            return View();
        }

        // POST: /ChargeNurse/Task/Create
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(TaskItem task)
        {
            ModelState.Remove("Handover");
            ModelState.Remove("CompletedByUserId");

            var userId = _userManager.GetUserId(User);

            // SECURITY CHECK: Ensure they aren't tampering with the form to attach a task to someone else's handover
            var isAuthorized = await _context.Handovers.AnyAsync(h =>
                h.HandoverId == task.HandoverId &&
                (h.FromUserId == userId || h.ToUserId == userId));

            if (!isAuthorized && !User.IsInRole("SystemAdmin"))
            {
                return Forbid(); // Returns 403 Access Denied
            }

            if (ModelState.IsValid)
            {
                _context.Add(task);
                await _context.SaveChangesAsync();

                // --- AUDIT LOG ---
                var currentUser = await _userManager.GetUserAsync(User);
                if (currentUser != null)
                {
                    _context.AuditLogs.Add(new AuditLog
                    {
                        UserId = currentUser.Id,
                        UserName = currentUser.FullName,
                        Action = $"Created Task: '{task.Description}'",
                        EntityType = "TaskItem",
                        EntityId = task.TaskId.ToString(),
                        Timestamp = DateTime.UtcNow
                    });
                    await _context.SaveChangesAsync();
                }
                // --- AUDIT LOG END ---

                TempData["Success"] = "Task created successfully.";
                return RedirectToAction(nameof(Index));
            }

            // Reload dropdown if validation fails
            var handovers = await _context.Handovers
                .Include(h => h.Patient)
                .Where(h => h.FromUserId == userId || h.ToUserId == userId)
                .Select(h => new {
                    h.HandoverId,
                    Display = "Handover #" + h.HandoverId + " - Patient: " + h.Patient.FirstName + " " + h.Patient.LastName
                })
                .ToListAsync();

            ViewBag.HandoverId = new SelectList(handovers, "HandoverId", "Display", task.HandoverId);

            return View(task);
        }

        // GET: /ChargeNurse/Task/Edit/5
        public async Task<IActionResult> Edit(int? id)
        {
            if (id == null) return NotFound();

            var task = await _context.TaskItems
                .Include(t => t.Handover)
                .FirstOrDefaultAsync(t => t.TaskId == id);

            if (task == null) return NotFound();

            // SECURITY: Block users from editing tasks on other people's handovers
            var userId = _userManager.GetUserId(User);
            if ((User.IsInRole("ChargeNurse") || User.IsInRole("FloorNurse"))
                && task.Handover.FromUserId != userId && task.Handover.ToUserId != userId)
            {
                return Forbid();
            }

            return View(task);
        }

        // POST: /ChargeNurse/Task/Edit/5
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(int id, TaskItem task)
        {
            if (id != task.TaskId) return NotFound();

            ModelState.Remove("Handover");

            if (ModelState.IsValid)
            {
                try
                {
                    // Automatically record the completion time if marked as complete
                    if (task.IsCompleted && task.CompletedAt == null)
                    {
                        task.CompletedAt = DateTime.UtcNow;
                    }

                    _context.Update(task);
                    await _context.SaveChangesAsync();

                    // --- AUDIT LOG ---
                    var currentUser = await _userManager.GetUserAsync(User);
                    if (currentUser != null)
                    {
                        _context.AuditLogs.Add(new AuditLog
                        {
                            UserId = currentUser.Id,
                            UserName = currentUser.FullName,
                            Action = task.IsCompleted ? $"Marked Task as Completed: '{task.Description}'" : $"Updated Task: '{task.Description}'",
                            EntityType = "TaskItem",
                            EntityId = task.TaskId.ToString(),
                            Timestamp = DateTime.UtcNow
                        });
                        await _context.SaveChangesAsync();
                    }
                    // --- AUDIT LOG END ---

                    TempData["Success"] = "Task updated successfully.";
                }
                catch (DbUpdateConcurrencyException)
                {
                    if (!_context.TaskItems.Any(e => e.TaskId == id)) return NotFound();
                    else throw;
                }
                return RedirectToAction(nameof(Index));
            }
            return View(task);
        }
    }
}