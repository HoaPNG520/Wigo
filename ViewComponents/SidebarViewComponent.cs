using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Wigo.Data;
using Wigo.Helpers;
using Wigo.Models.Enums;

namespace Wigo.ViewComponents
{
    /// <summary>
    /// Admin sidebar — port of SidebarContent in components/product/admin-shell.tsx
    /// (organisation card, main navigation, recent projects, footer links).
    /// </summary>
    public class SidebarViewComponent : ViewComponent
    {
        private readonly WigoDbContext _context;

        public SidebarViewComponent(WigoDbContext context)
        {
            _context = context;
        }

        public async Task<IViewComponentResult> InvokeAsync(string? activeProjectId = null)
        {
            var recentProjects = await _context.Projects
                .Where(p => p.Status != ProjectStatus.Closed && !p.IsArchived)
                .OrderBy(p => p.Id)
                .Take(3)
                .Select(p => new SidebarProjectItem
                {
                    Id = p.Id,
                    Name = p.Name,
                    Status = p.Status,
                    PendingCount = p.Expenses.Count(e => e.Status == ExpenseStatus.Pending || e.Status == ExpenseStatus.NeedsMore)
                })
                .ToListAsync();

            int? workingProjectId = int.TryParse(activeProjectId, out var ap) ? ap : HttpContext.Request.ActiveProjectId();
            workingProjectId ??= await _context.Projects.Where(p => !p.IsArchived && p.Status == ProjectStatus.Active).OrderBy(p => p.Id).Select(p => (int?)p.Id).FirstOrDefaultAsync();

            var model = new SidebarViewModel
            {
                ActiveProjectId = activeProjectId,
                WorkingProjectId = workingProjectId,
                RecentProjects = recentProjects,
                ProjectCount = await _context.Projects.CountAsync(),
                PendingTotal = await _context.Expenses.CountAsync(e => e.Status == ExpenseStatus.Pending || e.Status == ExpenseStatus.NeedsMore),
                Controller = ViewContext.RouteData.Values["controller"]?.ToString() ?? string.Empty,
                Action = ViewContext.RouteData.Values["action"]?.ToString() ?? string.Empty
            };

            return View(model);
        }
    }

    public class SidebarViewModel
    {
        public string? ActiveProjectId { get; set; }
        /// <summary>Project used by "Hàng chờ Thu · Chi" and "Báo cáo" (the React app's activeProject).</summary>
        public int? WorkingProjectId { get; set; }
        public List<SidebarProjectItem> RecentProjects { get; set; } = new();
        public int ProjectCount { get; set; }
        public int PendingTotal { get; set; }
        public string Controller { get; set; } = string.Empty;
        public string Action { get; set; } = string.Empty;
    }

    public class SidebarProjectItem
    {
        public int Id { get; set; }
        public string Name { get; set; } = string.Empty;
        public ProjectStatus Status { get; set; }
        public int PendingCount { get; set; }
    }
}
