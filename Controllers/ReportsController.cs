using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Wigo.Services;

namespace Wigo.Controllers;

[Authorize]
public class ReportsController : Controller
{
    private readonly IProjectService _projectService;

    public ReportsController(IProjectService projectService)
    {
        _projectService = projectService;
    }

    [HttpGet]
    public async Task<IActionResult> Index()
    {
        // Get all projects so the user can choose which one to view a report for
        var vm = await _projectService.GetProjectsAsync();
        return View(vm);
    }
}