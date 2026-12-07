using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using PUPaperTracker.Data;
using PUPaperTracker.Helpers;
using PUPaperTracker.Models;
using PUPaperTracker.Services;

namespace PUPaperTracker.Controllers;

[Authorize(Roles = "Student")]
public class StudentController : Controller
{
    private const long MaxFileSize = 20 * 1024 * 1024; // 20 MB
    private const int MaxCoAuthors = 4;

    private readonly AppDbContext _db;
    private readonly PdfTextService _pdf;
    private readonly SimilarityService _sim;
    private readonly RepositoryService _repo;

    public StudentController(AppDbContext db, PdfTextService pdf, SimilarityService sim, RepositoryService repo)
    {
        _db = db;
        _pdf = pdf;
        _sim = sim;
        _repo = repo;
    }

    // Student portal home: proposals I wrote or co-wrote
    public async Task<IActionResult> Index()
    {
        var id = User.GetUserId();
        var proposals = await _db.Proposals
            .Include(p => p.Faculty).Include(p => p.Student).Include(p => p.CoAuthors)
            .Where(p => !p.IsDeleted && (p.StudentId == id || p.CoAuthors.Any(c => c.Id == id)))
            .OrderByDescending(p => p.SubmittedAt).ToListAsync();
        return View(proposals);
    }

    // ---------- Submit a new proposal (and choose the adviser / panelist) ----------
    [HttpGet]
    public async Task<IActionResult> Submit()
    {
        await LoadFacultyAsync();
        return View(new SubmitProposalViewModel());
    }

    [HttpPost, ValidateAntiForgeryToken, RequestSizeLimit(30_000_000)]
    public async Task<IActionResult> Submit(SubmitProposalViewModel model)
    {
        ValidatePdf(model);
        if (!await FacultyExistsAsync(model.FacultyId))
            ModelState.AddModelError(nameof(model.FacultyId), "Please choose an adviser / panelist.");

        var studentId = User.GetUserId();
        var me = await _db.Users.AsNoTracking().FirstAsync(u => u.Id == studentId);
        var (coAuthors, coError) = await FindCoAuthorsAsync(model.CoAuthorIds, me.IdNumber);
        if (coError != null)
            ModelState.AddModelError(nameof(model.CoAuthorIds), coError);

        if (!ModelState.IsValid)
        {
            await LoadFacultyAsync();
            return View(model);
        }

        string storedName, text;
        try
        {
            (storedName, text) = await _pdf.SaveAndExtractAsync(model.PdfFile!);
        }
        catch (InvalidDataException ex)
        {
            ModelState.AddModelError(nameof(model.PdfFile), ex.Message);
            await LoadFacultyAsync();
            return View(model);
        }

        var result = await _sim.CheckPaperAsync(model.Title, model.Abstract, text);

        var proposal = new Proposal
        {
            Title = model.Title.Trim(),
            Abstract = model.Abstract,
            FileName = storedName,
            ExtractedText = text,
            StudentId = studentId,
            CoAuthors = coAuthors,
            FacultyId = model.FacultyId,
            AdviserStatus = RequestStatus.Pending,
            TitlePercent = result.TitlePercent,
            AbstractPercent = result.AbstractPercent,
            PdfPercent = result.PdfPercent,
            FlagTitle = result.TitleFlagged,
            FlagAbstract = result.AbstractFlagged,
            FlagPdf = result.PdfFlagged,
            // A flagged proposal still goes to the adviser, who examines it manually
            Status = result.IsFlagged ? ProposalStatus.Flagged : ProposalStatus.Passed,
            SubmittedAt = DateTime.Now,
            Matches = result.Matches
        };
        _db.Proposals.Add(proposal);
        await _db.SaveChangesAsync();

        TempData["ClearDraftKey"] = $"pupaper.submitDraft.{studentId}";   // the saved draft is no longer needed
        return RedirectToAction(nameof(Result), new { id = proposal.Id });
    }

    // ---------- Edit and resubmit (after a revision request or when the adviser declined) ----------
    [HttpGet]
    public async Task<IActionResult> Edit(int id)
    {
        var proposal = await LoadEditableAsync(id);
        if (proposal == null) return NotFound();

        await PrepareEditAsync(proposal);
        return View("Submit", new SubmitProposalViewModel
        {
            Title = proposal.Title,
            Abstract = proposal.Abstract,
            CoAuthorIds = string.Join(", ", proposal.CoAuthors.Select(c => c.IdNumber)),
            FacultyId = proposal.FacultyId
        });
    }

    [HttpPost, ValidateAntiForgeryToken, RequestSizeLimit(30_000_000)]
    public async Task<IActionResult> Edit(int id, SubmitProposalViewModel model)
    {
        var proposal = await LoadEditableAsync(id);
        if (proposal == null) return NotFound();

        // An adviser who already accepted stays; otherwise the student may choose again
        var adviserLocked = proposal.AdviserStatus == RequestStatus.Accepted;

        ValidatePdf(model);
        if (!adviserLocked && !await FacultyExistsAsync(model.FacultyId))
            ModelState.AddModelError(nameof(model.FacultyId), "Please choose an adviser / panelist.");

        var (coAuthors, coError) = await FindCoAuthorsAsync(model.CoAuthorIds, proposal.Student!.IdNumber);
        if (coError != null)
            ModelState.AddModelError(nameof(model.CoAuthorIds), coError);

        if (!ModelState.IsValid)
        {
            await PrepareEditAsync(proposal);
            return View("Submit", model);
        }

        string storedName, text;
        try
        {
            (storedName, text) = await _pdf.SaveAndExtractAsync(model.PdfFile!);
        }
        catch (InvalidDataException ex)
        {
            ModelState.AddModelError(nameof(model.PdfFile), ex.Message);
            await PrepareEditAsync(proposal);
            return View("Submit", model);
        }

        var result = await _sim.CheckPaperAsync(model.Title, model.Abstract, text);

        var oldFile = proposal.FileName;
        proposal.Title = model.Title.Trim();
        proposal.Abstract = model.Abstract;
        proposal.FileName = storedName;
        proposal.ExtractedText = text;
        proposal.TitlePercent = result.TitlePercent;
        proposal.AbstractPercent = result.AbstractPercent;
        proposal.PdfPercent = result.PdfPercent;
        proposal.FlagTitle = result.TitleFlagged;
        proposal.FlagAbstract = result.AbstractFlagged;
        proposal.FlagPdf = result.PdfFlagged;
        proposal.ExaminationFinding = null;   // the new version gets a new examination
        proposal.SubmittedAt = DateTime.Now;
        proposal.Status = result.IsFlagged
            ? ProposalStatus.Flagged
            : adviserLocked ? ProposalStatus.Resubmitted : ProposalStatus.Passed;

        if (!adviserLocked)
        {
            proposal.FacultyId = model.FacultyId;
            proposal.AdviserStatus = RequestStatus.Pending;
        }

        proposal.CoAuthors.Clear();
        proposal.CoAuthors.AddRange(coAuthors);

        _db.SimilarityMatches.RemoveRange(proposal.Matches);
        proposal.Matches = result.Matches;

        await _db.SaveChangesAsync();
        _pdf.Delete(oldFile);   // the old version of the file is replaced

        TempData["ClearDraftKey"] = $"pupaper.editDraft.{proposal.StudentId}.{proposal.Id}";
        return RedirectToAction(nameof(Result), new { id = proposal.Id });
    }

    // Shows the three similarity checks and the closest papers of one proposal
    public async Task<IActionResult> Result(int id)
    {
        var studentId = User.GetUserId();
        var proposal = await _db.Proposals
            .Include(p => p.Matches).Include(p => p.Faculty).Include(p => p.Student).Include(p => p.CoAuthors)
            .FirstOrDefaultAsync(p => p.Id == id && !p.IsDeleted && (p.StudentId == studentId || p.CoAuthors.Any(c => c.Id == studentId)));
        if (proposal == null) return NotFound();

        ViewBag.Limits = await _sim.GetLimitsAsync();
        return View(proposal);
    }

    // ---------- Delete a draft the student no longer needs ----------
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteDraft(int id)
    {
        var proposal = await LoadEditableAsync(id);   // main author only, and never an approved or under-review proposal
        if (proposal == null) return NotFound();

        var fileName = proposal.FileName;
        TempData["ClearDraftKey"] = $"pupaper.editDraft.{proposal.StudentId}.{proposal.Id}";

        _db.Proposals.Remove(proposal);   // its matches and co-author links go with it
        await _db.SaveChangesAsync();
        _pdf.Delete(fileName);

        TempData["Success"] = "The draft was deleted.";
        return RedirectToAction(nameof(Index));
    }

    // ---------- Title uniqueness check ----------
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

    // ---------- Suggestions while typing a co-author's ID number ----------
    [HttpGet]
    public async Task<IActionResult> FindStudents(string? term)
    {
        term = (term ?? "").Trim().ToUpperInvariant();
        if (term.Length < 2) return Json(new List<object>());

        var me = User.GetUserId();
        var students = await _db.Users.AsNoTracking()
            .Where(u => u.Role == UserRole.Student && !u.IsDeleted && u.Id != me && u.IdNumber.Contains(term))
            .OrderBy(u => u.IdNumber).Take(8)
            .Select(u => new { u.IdNumber, u.FullName })
            .ToListAsync();
        return Json(students);
    }

    // ---------- Search the capstone repository (archive + approved proposals) ----------
    public async Task<IActionResult> Repository(string? q)
    {
        ViewBag.Query = q;
        return View(await _repo.SearchAsync(q));
    }

    // ---------- helpers ----------
    private void ValidatePdf(SubmitProposalViewModel model)
    {
        if (model.PdfFile == null || model.PdfFile.Length == 0)
            ModelState.AddModelError(nameof(model.PdfFile), "Please choose a PDF file.");
        else if (!model.PdfFile.FileName.EndsWith(".pdf", StringComparison.OrdinalIgnoreCase))
            ModelState.AddModelError(nameof(model.PdfFile), "Only PDF files are allowed.");
        else if (model.PdfFile.Length > MaxFileSize)
            ModelState.AddModelError(nameof(model.PdfFile), "The file is larger than 20 MB.");
    }

    private Task<bool> FacultyExistsAsync(int facultyId) =>
        _db.Users.AnyAsync(u => u.Id == facultyId && u.Role == UserRole.Faculty && !u.IsDeleted);

    // Turns "ID1, ID2" into student accounts; returns an error message when something is wrong
    private async Task<(List<User> CoAuthors, string? Error)> FindCoAuthorsAsync(string? ids, string myIdNumber)
    {
        var requested = (ids ?? "")
            .Split(new[] { ',', ';', ' ', '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries)
            .Select(IdNumberRules.Normalize)
            .Where(x => x != myIdNumber)
            .Distinct()
            .ToList();

        if (requested.Count > MaxCoAuthors)
            return (new List<User>(), $"You can add up to {MaxCoAuthors} co-authors.");
        if (requested.Count == 0)
            return (new List<User>(), null);

        var found = await _db.Users
            .Where(u => requested.Contains(u.IdNumber) && u.Role == UserRole.Student && !u.IsDeleted)
            .ToListAsync();

        var missing = requested.Except(found.Select(u => u.IdNumber)).ToList();
        if (missing.Count > 0)
            return (new List<User>(), $"No student account found for: {string.Join(", ", missing)}. Co-authors need an account made by the admin.");

        return (found, null);
    }

    // Only the main author can revise, and only while the proposal is not approved or under review
    private async Task<Proposal?> LoadEditableAsync(int id)
    {
        var studentId = User.GetUserId();
        var proposal = await _db.Proposals
            .Include(p => p.Student).Include(p => p.CoAuthors).Include(p => p.Matches)
            .FirstOrDefaultAsync(p => p.Id == id && !p.IsDeleted && p.StudentId == studentId);
        return proposal != null && proposal.CanBeRevised ? proposal : null;
    }

    private async Task PrepareEditAsync(Proposal proposal)
    {
        await LoadFacultyAsync();
        ViewBag.Editing = proposal;
        ViewBag.Limits = await _sim.GetLimitsAsync();
    }

    private async Task LoadFacultyAsync() =>
        ViewBag.Faculty = await _db.Users.AsNoTracking()
            .Where(u => u.Role == UserRole.Faculty && !u.IsDeleted).OrderBy(u => u.FullName).ToListAsync();
}
