

using CaseInvestigationManagementSystem.Models;
using CaseInvestigationManagementSystem.Repositories;
using Microsoft.AspNetCore.Mvc;

public class AdminController : Controller
{
    private readonly ICaseRepository Case;
    private readonly IUserRepository user;
    private readonly IAuditRepository audit;
    
    //Constructor injection for repositories
    public AdminController(ICaseRepository caseRepository, IUserRepository userRepository, IAuditRepository auditRepository)
    {
        Case = caseRepository;
        user = userRepository;
        audit = auditRepository;
    }

    private bool HasRole => HttpContext.Session.GetString("role") == "Admin" &&
        HttpContext.Session.GetInt32("user_id") is > 0;

    public IActionResult Index()
    {
        if (!HasRole)
        {
            return RedirectToAction("Login", "User");
        }
        var Allcases = Case.GetALLCase(null);
        return View(Allcases);
    }
    public IActionResult CaseDetails(int id)
    {
        if (!HasRole)
            return RedirectToAction("Login", "User");

        var caseDetail = Case.GetCaseById(id);
        if (caseDetail.case_id == 0) return NotFound();

        var auditData = audit.GetAuditTrailByCaseId(id);
        Console.WriteLine("Audit Count: " + auditData.Count);

        ViewBag.AuditTrail = auditData;
        ViewBag.Investigators = user.GetInvestigators();
        // ViewBag.AuditTrail = audit.GetAuditTrailByCaseId(id);
        return View(caseDetail);
    }

    [HttpPost]
    public IActionResult AssignInvestigator(int caseId, int investigatorId)
    {
        if (!HasRole) return StatusCode(403);
        if (Case.GetCaseById(caseId).case_id == 0) return NotFound();
        if (!user.GetInvestigators().Any(x => x.user_id == investigatorId)) return BadRequest("Invalid investigator.");
        Case.AssignCase(caseId, investigatorId);

        audit.AddAudit(new AuditTrailModel
        {
            case_id = caseId,
            user_id = HttpContext.Session
                     .GetInt32("user_id") ?? 0,
            action = "Investigator Assigned",
            old_status = null,
            new_status = null
        });
        return RedirectToAction("CaseDetails", new { id = caseId });
    }

    [HttpPost]
    public IActionResult SetPriority(int caseId, string priority)
    {
        if (!HasRole) return StatusCode(403);
        if (Case.GetCaseById(caseId).case_id == 0) return NotFound();
        if (priority is not ("Low" or "Medium" or "High" or "Critical")) return BadRequest("Invalid priority.");
        Case.SetPriority(caseId, priority);
        audit.AddAudit(new AuditTrailModel
        {
            case_id = caseId,
            user_id = HttpContext.Session.GetInt32("user_id") ?? 0,
            action = "Priority Set to " + priority,
            old_status = null,
            new_status = null
        });
        return RedirectToAction("CaseDetails", new { id = caseId });
    }

    [HttpPost]
    public IActionResult ChangeStatus(int caseId, string status)
    {
        if (!HasRole) return StatusCode(403);
        if (status is not ("Open" or "InReview" or "Resolved" or "Closed")) return BadRequest("Invalid status.");
        var currentCase = Case.GetCaseById(caseId);
        if (currentCase.case_id == 0) return NotFound();
        string oldStatus = currentCase.status ?? "";
        Case.ChangeStatus(caseId, status);
        audit.AddAudit(new AuditTrailModel
        {
            case_id = caseId,
            user_id = HttpContext.Session.GetInt32("user_id") ?? 0,
            action = "Status Changed",
            old_status = oldStatus,
            new_status = status
        });
        return RedirectToAction("CaseDetails", new { id = caseId });
    }

    public IActionResult Dashboard()
    {
        if (!HasRole)
            return RedirectToAction("Login", "User");

        var stats = Case.GetCaseStats();
        var priorityStats = Case.GetCasePriorityWise();
        ViewBag.TotalCases = stats.Values.Sum();
        ViewBag.TotalOpen = stats.GetValueOrDefault("Open", 0);
        ViewBag.TotalInReview = stats.GetValueOrDefault("InReview", 0);
        ViewBag.TotalResolved = stats.GetValueOrDefault("Resolved", 0);
        ViewBag.TotalClosed = stats.GetValueOrDefault("Closed", 0);
        ViewBag.PriorityStats = priorityStats;
        return View();
    }

    [HttpGet]
    public IActionResult GetStatusStats()
    {
        if (!HasRole) return StatusCode(403);
        var stats = Case.GetCaseStats();
        return Json(stats);
    }

    [HttpGet]
    public IActionResult GetPriorityStats()
    {
        if (!HasRole) return StatusCode(403);
        var stats = Case.GetCasePriorityWise();
        return Json(stats);
    }
}