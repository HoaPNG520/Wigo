using System.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using Wigo.Models;

namespace Wigo.Controllers;

public class HomeController : Controller
{
    private readonly ILogger<HomeController> _logger;

    public HomeController(ILogger<HomeController> logger)
    {
        _logger = logger;
    }

    public IActionResult Index()
    {
        if (User.Identity?.IsAuthenticated == true)
        {
            if (User.IsInRole("FinanceLead") || User.IsInRole("Admin"))
                return RedirectToAction("Index", "Expenses");
            if (User.IsInRole("Member"))
                return RedirectToAction("Submit", "Member");
            if (User.IsInRole("Sponsor") || User.IsInRole("Public"))
                return RedirectToAction("Portal", "Public");
        }
        return View(); // Landing page with role launcher
    }

    public IActionResult Privacy()
    {
        return View();
    }

    [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
    public IActionResult Error()
    {
        return View(new ErrorViewModel { RequestId = Activity.Current?.Id ?? HttpContext.TraceIdentifier });
    }
}
