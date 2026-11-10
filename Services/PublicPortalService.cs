using Microsoft.EntityFrameworkCore;
using Wigo.Data;
using Wigo.Models;
using Wigo.Models.Enums;
using Wigo.ViewModels;

namespace Wigo.Services;

public class PublicPortalService : IPublicPortalService
{
    private readonly WigoDbContext _ctx;

    public PublicPortalService(WigoDbContext ctx)
    {
        _ctx = ctx;
    }

    public async Task<TrackingPortalViewModel> GetPortalAsync(string? token)
    {
        var vm = new TrackingPortalViewModel();

        if (string.IsNullOrWhiteSpace(token))
        {
            // Load demo data for ttce-2026 project
            var demoProject = await _ctx.Projects
                .Include(p => p.Expenses)
                .FirstOrDefaultAsync(p => p.Name == "ttce-2026");

            if (demoProject != null)
            {
                vm.ProjectName = demoProject.Name;
                vm.ProjectDescription = demoProject.Description;
                vm.ProjectBudget = demoProject.Budget;
                vm.Expenses = demoProject.Expenses.Select(e => new PublicExpenseViewModel
                {
                    Id = e.Id,
                    Description = e.Description ?? string.Empty,
                    Amount = e.Amount,
                    Currency = e.Currency,
                    Status = e.Status,
                    CreatedDate = e.CreatedDate
                }).ToList();
                vm.TokenFound = true;
            }
            else
            {
                vm.TokenFound = false;
                vm.ErrorMessage = "Không tìm thấy dự án mẫu.";
            }

            return vm;
        }

        // Token provided - look up tracking token
        var trackingToken = await _ctx.TrackingTokens
            .FirstOrDefaultAsync(t => t.Token == token);

        if (trackingToken == null)
        {
            vm.TokenFound = false;
            vm.ErrorMessage = "Mã theo dõi không hợp lệ hoặc đã hết hạn.";
            return vm;
        }

        // Load project and expenses associated with this token
        if (trackingToken.ExpenseId.HasValue)
        {
            var expense = await _ctx.Expenses
                .Include(e => e.Project)
                .FirstOrDefaultAsync(e => e.Id == trackingToken.ExpenseId.Value);

            if (expense != null && expense.Project != null)
            {
                vm.ProjectName = expense.Project.Name;
                vm.ProjectDescription = expense.Project.Description;
                vm.ProjectBudget = expense.Project.Budget;
                vm.Expenses = new List<PublicExpenseViewModel>
                {
                    new PublicExpenseViewModel
                    {
                        Id = expense.Id,
                        Description = expense.Description ?? string.Empty,
                        Amount = expense.Amount,
                        Currency = expense.Currency,
                        Status = expense.Status,
                        CreatedDate = expense.CreatedDate
                    }
                };
                vm.TokenFound = true;
                return vm;
            }
        }

        vm.TokenFound = false;
        vm.ErrorMessage = "Không tìm thấy chi phí liên kết với mã theo dõi này.";
        return vm;
    }
    public async Task<TrackingPortalViewModel?> GetPublicProjectDashboardAsync(int projectId)
    {
        var project = await _ctx.Projects.FirstOrDefaultAsync(p => p.Id == projectId);
        if (project == null) return null;

        // Chỉ lấy những khoản thu chi đã được "Đã ghi nhận" (Recorded) cho mục đích minh bạch
        var publicExpenses = await _ctx.Expenses
            .Where(e => e.ProjectId == projectId && e.Status == ExpenseStatus.Recorded)
            .OrderByDescending(e => e.CreatedDate)
            .Select(e => new ExpenseItemViewModel
            {
                Id = e.Id,
                Amount = e.Amount,
                Description = e.Description,
                CreatedDateFormatted = e.CreatedDate.ToString("dd/MM/yyyy")
            })
            .ToListAsync();

        return new TrackingPortalViewModel
        {
            ProjectName = project.Name,
            TotalIncome = publicExpenses.Where(e => e.Amount > 0).Sum(e => e.Amount),
            TotalExpense = publicExpenses.Where(e => e.Amount < 0).Sum(e => e.Amount),
            RecentTransactions = publicExpenses
        };
    }
}