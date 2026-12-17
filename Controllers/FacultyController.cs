using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using PUPaperTracker.Data;
using PUPaperTracker.Helpers;
using PUPaperTracker.Models;
using PUPaperTracker.Services;

namespace PUPaperTracker.Controllers;

[Authorize(Roles = "Faculty")]
public class FacultyController : Controller
{
    private readonly AppDbContext _db;
    private readonly RepositoryService _repo;
    private readonly SimilarityService _sim;
    private readonly ArchiveCache _cache;
    private readonly ArchiveService _archive;

    public FacultyController(AppDbContext db, RepositoryService repo, SimilarityService sim, ArchiveCache cache,
        ArchiveService archive)
    {
        _db = db;
        _repo = repo;
        _sim = sim;
        _cache = cache;
        _archive = archive;
    }

    // Faculty dashboard: proposals sent to ME, shown as consolidated group cards.
    // Proposals are grouped when they share the same member set OR the same submitting student.
    // Every proposal record stays separate; actions only apply to the selected proposal.
    public async Task<IActionResult> Index(string? filter)
    {
        var me = User.GetUserId();
        var proposals = await _db.Proposals.Include(p => p.Student).Include(p => p.CoAuthors)
            .Where(p => p.FacultyId == me && !p.IsDeleted)
            .OrderByDescending(p => p.SubmittedAt).ToListAsync();

        var groups = ProposalGrouping.BuildGroups(proposals)
            .Select(group =>
            {
                var capacity = ProposalGrouping.CapacityFor(group);
                return new FacultyProposalGroupViewModel
                {
                    Members = group.SelectMany(p => p.GetAuthors())
                        .GroupBy(a => a.Id).Select(g => g.First())
                        .OrderBy(a => a.FullName).ToList(),
                    Proposals = group.OrderByDescending(p => p.SubmittedAt).ToList(),
                    RejectionCount = capacity.RejectionCount,
                    HasApproved = capacity.HasApproved,
                    AllRejected = capacity.AllRejected
                };
            })
            .ToList();

        var normalized = (filter ?? "all").Trim().ToLowerInvariant();
        if (normalized == "requests")
            groups = groups.Where(g => g.HasPendingRequest).ToList();
        else if (normalized == "approved")
            groups = groups.Where(g => g.HasApproved).ToList();
        else if (normalized == "rejected")
            groups = groups.Where(g => g.AllRejected).ToList();
        else
            normalized = "all";

        ViewBag.Filter = normalized;
        ViewBag.PendingRequests = await _db.Proposals.CountAsync(p =>
            p.FacultyId == me && !p.IsDeleted && p.AdviserStatus == RequestStatus.Pending);
        ViewBag.TotalGroups = groups.Count;
        return View(groups);
    }

    // Open one proposal sent to me
    [HttpGet]
    public async Task<IActionResult> Review(int id)
    {
        var proposal = await FindAssignedProposalAsync(id);
        if (proposal == null) return NotFound();

        // Group context for the three-rejection rule and the group-wide approval lock.
        var all = await _db.Proposals.Include(p => p.Student).Include(p => p.CoAuthors)
            .Where(p => !p.IsDeleted).ToListAsync();
        var group = ProposalGrouping.GroupForProposal(all, proposal);
        ViewBag.GroupProposals = group;
        ViewBag.GroupCapacity = ProposalGrouping.CapacityFor(group);
        ViewBag.GroupHasApproved = ProposalGrouping.GroupHasApproved(group);
        ViewBag.Limits = await _sim.GetLimitsAsync();
        return View(proposal);
    }

    // Accept or reject the advisership for this proposal
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Respond(int id, bool accept)
    {
        var proposal = await FindAssignedProposalAsync(id);
        if (proposal == null || proposal.AdviserStatus != RequestStatus.Pending) return NotFound();

        proposal.AdviserStatus = accept ? RequestStatus.Accepted : RequestStatus.Rejected;
        await AddProposalNotificationsAsync(proposal,
            accept ? "Your adviser accepted the review request." : "Your adviser declined the review request.", null);
        await _db.SaveChangesAsync();

        TempData[accept ? "Success" : "Info"] = accept
            ? $"You accepted the advisership request for \"{proposal.Title}\"."
            : $"You declined the advisership request for \"{proposal.Title}\".";

        return accept ? RedirectToAction(nameof(Review), new { id }) : RedirectToAction(nameof(Index));
    }

    // Approve or request a revision (only after accepting the advisership)
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Review(int id, string decision, string? comment, string? finding)
    {
        var proposal = await FindAssignedProposalAsync(id);
        if (proposal == null) return NotFound();
        if (decision is not ("approve" or "revise")) return BadRequest();
        if (proposal.AdviserStatus != RequestStatus.Accepted) return BadRequest();
        if (proposal.Status == ProposalStatus.Approved) return BadRequest();   // approved titles are final

        var previousStatus = proposal.Status;
        var previousComment = proposal.FacultyComment;
        var previousFinding = proposal.ExaminationFinding;

        // A flagged proposal must be examined manually first: the adviser records what the similarities are
        if (proposal.IsFlagged)
        {
            if (finding == null || !ExaminationFindings.All.Contains(finding))
            {
                TempData["Error"] = "Choose the finding of your manual examination first.";
                return RedirectToAction(nameof(Review), new { id });
            }
            if (decision == "approve" && finding == ExaminationFindings.Copied)
            {
                TempData["Error"] = "A proposal with substantial copied content cannot be approved. Request a revision instead.";
                return RedirectToAction(nameof(Review), new { id });
            }
            proposal.ExaminationFinding = finding;
        }
        else
        {
            proposal.ExaminationFinding = null;
        }

        proposal.Status = decision == "approve" ? ProposalStatus.Approved : ProposalStatus.RevisionRequested;
        proposal.FacultyComment = comment;

        if (proposal.Status != previousStatus
            || !string.Equals(proposal.FacultyComment, previousComment, StringComparison.Ordinal)
            || !string.Equals(proposal.ExaminationFinding, previousFinding, StringComparison.Ordinal))
        {
            var update = proposal.Status == ProposalStatus.Approved
                ? "Your adviser approved the proposal."
                : "Your adviser requested a revision.";
            await AddProposalNotificationsAsync(proposal, update, proposal.FacultyComment);
        }

        // An approved title is recorded in the similarity archive so future checks compare against it.
        // It is NOT added to the public Capstone Repository; that stays under Admin archive management.
        if (proposal.Status == ProposalStatus.Approved
            && !await _db.ArchivePapers.AnyAsync(a => a.ProposalId == proposal.Id))
        {
            _db.ArchivePapers.Add(new ArchivePaper
            {
                Title = proposal.Title,
                Authors = string.Join(", ", proposal.GetAuthors().Select(a => a.FullName)),
                Year = DateTime.Now.Year,
                Abstract = proposal.Abstract,
                FileName = proposal.FileName,
                ExtractedText = proposal.ExtractedText,
                ProposalId = proposal.Id
            });
        }

        await _db.SaveChangesAsync();
        if (proposal.Status == ProposalStatus.Approved) _cache.Invalidate();   // the similarity archive has a new title

        TempData["Success"] = decision == "approve"
            ? $"\"{proposal.Title}\" was approved. Editing and resubmission are now locked for the whole group."
            : $"A revision was requested for \"{proposal.Title}\".";
        return RedirectToAction(nameof(Index));
    }

    // Capstone repository (same V2 repository screen, with faculty-scoped links)
    public async Task<IActionResult> Repository(string? q, string? source, int? yearFrom, int? yearTo)
    {
        var page = new RepositoryPageViewModel
        {
            Query = q,
            Source = NormalizeSource(source),
            YearFrom = NormalizeYear(yearFrom),
            YearTo = NormalizeYear(yearTo),
            DetailsController = nameof(FacultyController).Replace("Controller", ""),
            ViewPdfAction = nameof(DocumentController.ViewRepository),
            DownloadPdfAction = nameof(DocumentController.DownloadRepository)
        };
        return View(await _repo.SearchPageAsync(page));
    }

    // Faculty paper details (same shared layout as the student / guest repository)
    [HttpGet]
    public async Task<IActionResult> Details(int id)
    {
        var paper = await _repo.FindRepositoryPaperAsync(id);
        if (paper == null)
        {
            Response.StatusCode = StatusCodes.Status404NotFound;
            return View("PaperUnavailable", "This paper is not available in the repository.");
        }

        return View(new PaperDetailsViewModel
        {
            Paper = paper,
            HasStoredFile = !string.IsNullOrWhiteSpace(paper.FileName),
            CanOpenPdf = _archive.ResolvePublicPdfPath(paper) != null,
            BackController = "Faculty",
            BackAction = nameof(Repository),
            ViewPdfAction = nameof(DocumentController.ViewRepository),
            DownloadPdfAction = nameof(DocumentController.DownloadRepository)
        });
    }

    // Title uniqueness check, same as the student side
    [HttpGet]
    public IActionResult TitleCheck() => View(new TitleCheckViewModel());

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> TitleCheck(TitleCheckViewModel model)
    {
        if (!ModelState.IsValid) return View(model);

        model.Matches = await _sim.CheckTitleAsync(model.Title);
        model.Threshold = (await _sim.GetLimitsAsync()).TitleThreshold;
        return View(model);
    }

    // A panelist can only open proposals that were sent to them and that they did not reject
    private async Task<Proposal?> FindAssignedProposalAsync(int proposalId)
    {
        var me = User.GetUserId();
        return await _db.Proposals.Include(p => p.Student).Include(p => p.CoAuthors).Include(p => p.Matches)
            .FirstOrDefaultAsync(p => p.Id == proposalId
                && p.FacultyId == me
                && !p.IsDeleted
                && p.AdviserStatus != RequestStatus.Rejected);
    }

    private static string NormalizeSource(string? source) => source?.ToLowerInvariant() switch
    {
        "archive" => "archive",
        _ => "all"
    };

    private static int? NormalizeYear(int? year) =>
        year.HasValue && year.Value >= 1900 && year.Value <= 2100 ? year.Value : null;

    private async Task AddProposalNotificationsAsync(Proposal proposal, string update, string? remarks)
    {
        var recipientIds = proposal.CoAuthors.Select(author => author.Id)
            .Append(proposal.StudentId)
            .Distinct()
            .ToList();

        var adviserName = User.Identity?.Name ?? "Your adviser";
        var now = DateTime.Now;
        _db.ProposalNotifications.AddRange(recipientIds.Select(recipientId => new ProposalNotification
        {
            RecipientUserId = recipientId,
            ProposalId = proposal.Id,
            ProposalTitle = proposal.Title,
            AdviserName = adviserName,
            UpdateText = update,
            Remarks = string.IsNullOrWhiteSpace(remarks) ? null : remarks.Trim(),
            CreatedAt = now,
            IsRead = false
        }));
        await Task.CompletedTask;
    }
}
