using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Wigo.Services;

namespace Wigo.Controllers;

[AllowAnonymous]
public class PortalController : Controller
{
    private readonly IPublicPortalService _portalService;
    private readonly IReportExportService _reportService;

    public PortalController(IPublicPortalService portalService, IReportExportService reportService)
    {
        _portalService = portalService;
        _reportService = reportService;
    }

    [HttpGet]
    [Route("Portal")]
    public async Task<IActionResult> Index(string? token, int projectId = 1)
    {
        if (!string.IsNullOrWhiteSpace(token))
        {
            var tokenVm = await _portalService.GetPortalAsync(token);
            return View("Project", tokenVm);
        }

        return RedirectToAction(nameof(Project), new { projectId });
    }

    [HttpGet]
    [Route("Portal/{projectId:int}")]
    public async Task<IActionResult> Project(int projectId)
    {
        var dashboardData = await _portalService.GetPublicProjectDashboardAsync(projectId);
        if (dashboardData == null) return NotFound("Dự án không tồn tại hoặc chưa được công khai.");

        ViewData["ProjectId"] = projectId;
        return View(dashboardData);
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
    public async Task<IActionResult> Organization(string slug = "nhomnangam", int? year = null, string? sponsor = null)
    {
        var vm = await _portalService.GetOrganizationPortalAsync(slug, year, sponsor);
        return View(vm);
    }
}