
using CaseInvestigationManagementSystem.Models;
using CaseInvestigationManagementSystem.Repositories;
using Microsoft.AspNetCore.Mvc;


public class InvestigatorController : Controller
{
    private readonly ICaseRepository _cases;
    private readonly ICommentRepository _comment;
    private readonly IAuditRepository audit;
    public InvestigatorController(ICaseRepository caseRepository, ICommentRepository commentRepository, IAuditRepository auditRepository)
    {
        _cases = caseRepository;
        _comment = commentRepository;
        audit = auditRepository;
    }

    private bool HasRole => HttpContext.Session.GetString("role") == "Investigator" &&
        HttpContext.Session.GetInt32("user_id") is > 0;

    public IActionResult Index()
    {
        if (!HasRole)
            return RedirectToAction("Login", "User");

        int investigatorId = HttpContext.Session
                .GetInt32("user_id") ?? 0;
        var assignedCases = _cases.GetAssignedCases(investigatorId);
        return View(assignedCases);
    }

    public IActionResult CaseDetails(int id)
    {
        if (!HasRole)
            return RedirectToAction("Login", "User");

        var caseDetail = _cases.GetCaseById(id);
        if (caseDetail.case_id == 0 || caseDetail.assigned_to != HttpContext.Session.GetInt32("user_id"))
            return NotFound();
        ViewBag.Comment = _comment.GetCommentsByCaseId(id);
        return View(caseDetail);
    }

    [HttpPost]
    public IActionResult UpdateStatus(int caseId, string status)
    {
        if (!HasRole) return StatusCode(403);
        if (status is not ("Open" or "InReview" or "Resolved" or "Closed")) return BadRequest("Invalid status.");
        var caseModel = _cases.GetCaseById(caseId);
        if (caseModel.case_id == 0 || caseModel.assigned_to != HttpContext.Session.GetInt32("user_id")) return NotFound();
        var oldstatus = caseModel.status;
        _cases.ChangeStatus(caseId, status);
        audit.AddAudit(new AuditTrailModel
        {
            case_id = caseId,
            user_id = HttpContext.Session
                 .GetInt32("user_id") ?? 0,
            action = "Status Changed to" + status,
            old_status = oldstatus,
            new_status = status
        });
        return RedirectToAction("CaseDetails", new { id = caseId });
    }

    [HttpPost]
    public IActionResult AddComment(int caseId, string comment)
    {
        if (!HasRole) return StatusCode(403);
        var caseModel = _cases.GetCaseById(caseId);
        if (caseModel.case_id == 0 || caseModel.assigned_to != HttpContext.Session.GetInt32("user_id")) return NotFound();
        if (string.IsNullOrWhiteSpace(comment)) return BadRequest("Comment is required.");
        var Comments = new CommentModel
        {
            case_id = caseId,
            user_id = HttpContext.Session.GetInt32("user_id") ?? 0,
            comment = comment
        };
        _comment.AddComment(Comments);
        var status = caseModel.status;
        audit.AddAudit(new AuditTrailModel
        {
            case_id = caseId,
            user_id = HttpContext.Session
                 .GetInt32("user_id") ?? 0,
            action = "Comment Added" + comment,
            old_status = status,
            new_status = status
        });
        return RedirectToAction("CaseDetails", new { id = caseId });
    }
}