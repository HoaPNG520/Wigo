using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Wigo.Services;

namespace Wigo.Controllers;

[AllowAnonymous]
public class PortalController : Controller
{
    private readonly IPublicPortalService _portalService;

    public PortalController(IPublicPortalService portalService)
    {
        _portalService = portalService;
    }

    [HttpGet]
    [Route("Portal/{projectId}")]
    public async Task<IActionResult> Project(int projectId)
    {
        // Fetch approved financials and aggregate data for the sponsor view
        // The service should ONLY return expenses where Status == ExpenseStatus.Recorded
        var dashboardData = await _portalService.GetPublicProjectDashboardAsync(projectId);

        if (dashboardData == null) return NotFound("Dự án không tồn tại hoặc chưa được công khai.");

        return View(dashboardData);
    }
}