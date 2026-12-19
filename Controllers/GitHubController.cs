using CaseInvestigationManagementSystem.Services;
using Microsoft.AspNetCore.Mvc;

public class GitHubController : Controller
{
    private readonly GitHubIssueService _issues;

    public GitHubController(GitHubIssueService issues)
    {
        _issues = issues;
    }

    private bool HasSignedInRole =>
        HttpContext.Session.GetInt32("user_id") is > 0 &&
        HttpContext.Session.GetString("role") is "Admin" or "Investigator" or "User";

    [HttpGet]
    public IActionResult IssuePreview()
    {
        if (!HasSignedInRole)
            return RedirectToAction("Login", "User");

        return View();
    }

    [HttpGet]
    public async Task<IActionResult> Lookup([FromQuery] string? issueUrl, CancellationToken cancellationToken)
    {
        if (!HasSignedInRole)
            return Unauthorized(new { message = "Please sign in to use GitHub issue preview." });

        if (string.IsNullOrWhiteSpace(issueUrl))
            return BadRequest(new { message = "Enter a GitHub issue URL." });

        try
        {
            var issue = await _issues.GetPublicIssueAsync(issueUrl, cancellationToken);
            if (issue is null)
                return NotFound(new { message = "GitHub issue not found or it is not publicly accessible." });

            return Ok(issue);
        }
        catch (ArgumentException ex)
        {
            return BadRequest(new { message = ex.Message });
        }
        catch (HttpRequestException)
        {
            return StatusCode(StatusCodes.Status502BadGateway,
                new { message = "GitHub could not be reached. Please try again later." });
        }
    }
}
