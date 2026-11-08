using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Wigo.Models.Enums;
using Wigo.Services;
using Wigo.ViewModels;

namespace Wigo.Controllers;

[Authorize]
public class ProjectsController : Controller
{
    private readonly IProjectService _projectService;

    public ProjectsController(IProjectService projectService)
    {
        _projectService = projectService;
    }

    [HttpGet]
    public async Task<IActionResult> Index()
    {
        var vm = await _projectService.GetProjectsAsync();
        return View(vm);
    }

    [HttpGet]
    public async Task<IActionResult> Details(int? id)
    {
        if (id == null) return NotFound();

        var vm = await _projectService.GetProjectDetailsAsync(id);
        if (vm == null) return NotFound();
        return View(vm);
    }

    [HttpGet]
    public async Task<IActionResult> Create()
    {
        return View(await _projectService.GetProjectForCreateAsync());
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(ProjectCreateViewModel model)
    {
        if (!ModelState.IsValid) return View(model);
        if (await _projectService.CreateProjectAsync(model)) return RedirectToAction(nameof(Index));
        return View(model);
    }

    [HttpGet]
    public async Task<IActionResult> Edit(int? id)
    {
        if (id == null) return NotFound();

        var vm = await _projectService.GetProjectForEditAsync(id);
        if (vm == null) return NotFound();
        return View(vm);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(int id, ProjectEditViewModel model)
    {
        if (id != model.Id) return NotFound();

        if (!ModelState.IsValid) return View(model);
        if (await _projectService.UpdateProjectAsync(id, model)) return RedirectToAction(nameof(Index));
        return View(model);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> UpdateStatus(int? id, ProjectStatus status)
    {
        if (id == null) return NotFound();
        if (await _projectService.UpdateProjectStatusAsync(id, status)) return RedirectToAction(nameof(Index));
        return NotFound();
    }
    [HttpGet]
    public async Task<IActionResult> Report(int? id)
    {
        if (id == null) return NotFound();

        var vm = await _projectService.GetProjectDetailsAsync(id);
        if (vm == null) return NotFound();

        return View(vm);
    }
}