using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Wigo.Data;
using Wigo.Models.Enums;

namespace Wigo.ViewComponents
{
    public class SidebarViewComponent : ViewComponent
    {
        private readonly WigoDbContext _context;

        public SidebarViewComponent(WigoDbContext context)
        {
            _context = context;
        }

        public async Task<IViewComponentResult> InvokeAsync(string? activeProjectId = null)
        {
            // So sánh với ProjectStatus.Archived thay vì chuỗi
            var recentProjects = await _context.Projects
                .Where(p => p.Status != ProjectStatus.Active)
                .OrderByDescending(p => p.Id)
                .Take(3)
                .Select(p => new 
                {
                    p.Id,
                    p.Name,
                    p.Status,
                    PendingCount = p.Expenses.Count(e => e.Status == ExpenseStatus.Pending)
                })
                .ToListAsync();

            ViewBag.ActiveProjectId = activeProjectId;
            return View(recentProjects);
        }
    }
}