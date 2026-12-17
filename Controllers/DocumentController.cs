using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using PUPaperTracker.Data;
using PUPaperTracker.Helpers;
using PUPaperTracker.Models;

namespace PUPaperTracker.Controllers;

// Uploads stay in wwwroot/uploads so existing save/replace/delete code keeps working, but they are
// no longer served by UseStaticFiles. Every document goes through this authorization check first.
[Authorize]
public class DocumentController : Controller
{
    private readonly AppDbContext _db;
    private readonly IWebHostEnvironment _env;

    public DocumentController(AppDbContext db, IWebHostEnvironment env)
    {
        _db = db;
        _env = env;
    }

    public async Task<IActionResult> Download(string? file)
    {
        var storedName = Path.GetFileName(file ?? "");
        if (string.IsNullOrWhiteSpace(storedName) || storedName != file
            || storedName.Contains('/') || storedName.Contains('\\'))
            return NotFound();

        var allowed = await IsAllowedAsync(storedName);
        if (!allowed) return Forbid();

        var path = Path.Combine(_env.WebRootPath, "uploads", storedName);
        if (!System.IO.File.Exists(path)) return NotFound();

        var contentType = storedName.EndsWith(".docx", StringComparison.OrdinalIgnoreCase)
            ? "application/vnd.openxmlformats-officedocument.wordprocessingml.document"
            : "application/pdf";
        return PhysicalFile(path, contentType, enableRangeProcessing: true);
    }

    private async Task<bool> IsAllowedAsync(string storedName)
    {
        var userId = User.GetUserId();
        var isAdmin = User.IsInRole(nameof(UserRole.Admin));
        var isFaculty = User.IsInRole(nameof(UserRole.Faculty));
        var isStudent = User.IsInRole(nameof(UserRole.Student));

        if (await _db.ArchivePapers.AsNoTracking()
            .AnyAsync(a => !a.IsDeleted && a.FileName == storedName))
            return true;   // repository archive papers are available to signed-in users

        var proposal = await _db.Proposals.AsNoTracking()
            .Include(p => p.CoAuthors)
            .FirstOrDefaultAsync(p => !p.IsDeleted && p.FileName == storedName);
        if (proposal == null) return false;

        if (isAdmin) return true;
        if (isFaculty)
            return proposal.FacultyId == userId && proposal.AdviserStatus != RequestStatus.Rejected;
        if (isStudent)
            return proposal.StudentId == userId
                || proposal.CoAuthors.Any(c => c.Id == userId)
                || proposal.Status == ProposalStatus.Approved;   // approved titles also live in the repository
        return false;
    }
}
