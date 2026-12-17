using Microsoft.AspNetCore.Mvc;
using PUPaperTracker.Models;
using PUPaperTracker.Services;

namespace PUPaperTracker.Controllers;

// Guest mode: anyone can browse the capstone repository without an account or a login.
// There is no [Authorize] here on purpose, and nothing else in the app is reachable from this controller.
public class GuestController : Controller
{
    private readonly RepositoryService _repo;

    public GuestController(RepositoryService repo) => _repo = repo;

    public async Task<IActionResult> Index(string? q, string? source, int? yearFrom, int? yearTo)
    {
        var sourceValue = source?.ToLowerInvariant();
        var page = new RepositoryPageViewModel
        {
            Query = q,
            Source = sourceValue is "archive" or "approved" ? sourceValue : "all",
            YearFrom = yearFrom is >= 1900 and <= 2100 ? yearFrom : null,
            YearTo = yearTo is >= 1900 and <= 2100 ? yearTo : null,
            IsGuest = true
        };
        return View(await _repo.SearchPageAsync(page));
    }
}
