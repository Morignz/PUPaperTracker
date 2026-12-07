using Microsoft.AspNetCore.Mvc;
using PUPaperTracker.Services;

namespace PUPaperTracker.Controllers;

// Guest mode: anyone can browse the capstone repository without an account or a login.
// There is no [Authorize] here on purpose, and nothing else in the app is reachable from this controller.
public class GuestController : Controller
{
    private readonly RepositoryService _repo;

    public GuestController(RepositoryService repo) => _repo = repo;

    public async Task<IActionResult> Index(string? q)
    {
        ViewBag.Query = q;
        return View(await _repo.SearchAsync(q));
    }
}
