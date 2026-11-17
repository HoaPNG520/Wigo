using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Wigo.Services;
using Wigo.ViewModels;

namespace Wigo.Controllers;

/// <summary>Public screens of the tranbaoanh app: PublicPortal, PublicOrganization, PublicExpense, PublicOffline.</summary>
[AllowAnonymous]
public class PortalController : Controller
{
    private readonly IWigoUiService _ui;
    private readonly IReportExportService _reportService;

    public PortalController(IWigoUiService ui, IReportExportService reportService)
    {
        _ui = ui;
        _reportService = reportService;
    }

    [HttpGet]
    [Route("Portal")]
    public async Task<IActionResult> Index(string? token, int? projectId = null)
    {
        if (!string.IsNullOrWhiteSpace(token))
            return RedirectToAction("Portal", "Public", new { token });
        projectId ??= await _ui.DefaultProjectIdAsync();
        return projectId == null ? RedirectToAction(nameof(Organization)) : RedirectToAction(nameof(Project), new { projectId });
    }

    [HttpGet]
    [Route("Portal/{projectId:int}")]
    [Route("p/{projectId:int}")]
    public async Task<IActionResult> Project(int projectId)
    {
        var vm = await _ui.GetProjectPageAsync(projectId);
        if (vm == null) return NotFound();
        if (!vm.Project.PublicEnabled) return View("Offline", vm.Project);
        vm.Expenses = vm.Expenses.Where(e => e.Status == Models.Enums.ExpenseStatus.Recorded).ToList();
        return View(vm);
    }

    [HttpGet]
    [Route("Portal/Expense/{id:int}")]
    public async Task<IActionResult> Expense(int id)
    {
        var vm = await _ui.GetExpenseAsync(id);
        if (vm == null || vm.Expense.Status != Models.Enums.ExpenseStatus.Recorded) return NotFound();
        if (!vm.Project.PublicEnabled) return View("Offline", vm.Project);
        return View(vm);
    }

    [HttpGet]
    [Route("Portal/ExportPdf/{projectId:int}")]
    public async Task<IActionResult> ExportPdf(int projectId)
    {
        var bytes = await _reportService.GeneratePdfReportAsync(projectId, onlyRecorded: true);
        return File(bytes, "application/pdf", $"WIGO_MinhBach_DuAn_{projectId}.pdf");
    }

    [HttpGet]
    [Route("org/{slug?}")]
    [Route("Portal/Org/{slug?}")]
    public async Task<IActionResult> Organization(string slug = "nhomnangam", string? year = null, string? sponsor = null)
    {
        var vm = await _ui.GetPublicOrganizationAsync(year, sponsor);
        vm.Slug = slug;
        return View(vm);
    }
}
