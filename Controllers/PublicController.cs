using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Wigo.Services;
using Wigo.ViewModels;

namespace Wigo.Controllers;

[AllowAnonymous]
public class PublicController : Controller
{
    private readonly IPublicPortalService _portalService;

    public PublicController(IPublicPortalService portalService)
    {
        _portalService = portalService;
    }

    [HttpGet]
    public async Task<IActionResult> Portal(string? token)
    {
        var vm = await _portalService.GetPortalAsync(token);
        return View(vm);
    }

    [HttpGet]
    public IActionResult Track()
    {
        return View(new TrackingPortalViewModel());
    }

    [HttpPost]
    public IActionResult Track(TrackingPortalViewModel model)
    {
        if (!ModelState.IsValid) return View(model);
        return RedirectToAction(nameof(Portal), new { token = model.Token });
    }
}