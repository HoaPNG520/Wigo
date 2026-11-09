using Microsoft.EntityFrameworkCore;
using Wigo.Data;
using Wigo.Models;
using Wigo.Models.Enums;
using Wigo.ViewModels;

namespace Wigo.Services;

public class ExpenseService : IExpenseService
{
    private readonly WigoDbContext _ctx;
    private readonly IWebHostEnvironment _env;

    public ExpenseService(WigoDbContext ctx, IWebHostEnvironment env)
    {
        _ctx = ctx;
        _env = env;
    }
    public async Task<ExpenseListViewModel> GetExpensesAsync(int? projectId, ExpenseStatus? status, string? type)
    {
        var query = _ctx.Expenses
            .Include(e => e.Project)
            .AsQueryable();

        if (projectId.HasValue && projectId.Value > 0)
            query = query.Where(e => e.ProjectId == projectId.Value);

        if (status.HasValue)
            query = query.Where(e => e.Status == status.Value);

        if (!string.IsNullOrEmpty(type))
        {
            if (type.Equals("thu", StringComparison.OrdinalIgnoreCase))
                query = query.Where(e => e.Amount > 0);
            else if (type.Equals("chi", StringComparison.OrdinalIgnoreCase))
                query = query.Where(e => e.Amount < 0);
        }

        var expenses = await query
            .Select(e => new ExpenseItemViewModel
            {
                Id = e.Id,
                ProjectId = e.ProjectId,
                ProjectName = e.Project == null ? "N/A" : e.Project.Name,
                Amount = e.Amount,
                Currency = e.Currency,
                Description = e.Description ?? string.Empty,
                ReceiptUrl = e.ReceiptUrl ?? string.Empty,
                Status = e.Status,
                StatusLabel = e.Status == ExpenseStatus.Pending ? "Đang chờ" :
                            e.Status == ExpenseStatus.NeedsMore ? "Cần bổ sung" :
                            e.Status == ExpenseStatus.Recorded ? "Đã ghi" :
                            e.Status == ExpenseStatus.Rejected ? "Bị từ chối" : "Không xác định",
                StatusColor = e.Status == ExpenseStatus.Pending ? "bg-orange-100 text-orange-800" :
                              e.Status == ExpenseStatus.NeedsMore ? "bg-orange-100 text-orange-800" :
                              e.Status == ExpenseStatus.Recorded ? "bg-green-100 text-green-800" :
                              e.Status == ExpenseStatus.Rejected ? "bg-red-100 text-red-800" :
                              "bg-gray-100 text-gray-800",
                CreatedDate = e.CreatedDate,
                CreatedDateFormatted = e.CreatedDate.ToString("dd/MM/yyyy")
            })
            .ToListAsync();

        var vm = new ExpenseListViewModel
        {
            Expenses = expenses,
            ProjectId = projectId ?? 0,
            FilterStatus = status
        };

        return vm;
    }

    public async Task<List<object>> GetProjectsForDropdownAsync()
    {
        return await _ctx.Projects
            .Select(p => new { p.Id, p.Name })
            .ToListAsync<object>();
    }

    public async Task<bool> CreateExpenseAsync(ExpenseCreateViewModel model)
    {
        string? receiptUrl = null;

        // Xử lý upload file vật lý
        if (model.ReceiptFile != null && model.ReceiptFile.Length > 0)
        {
            var uploadsFolder = Path.Combine(_env.WebRootPath, "uploads", "receipts");
            if (!Directory.Exists(uploadsFolder)) Directory.CreateDirectory(uploadsFolder);

            // Tạo tên file unique để tránh trùng lặp
            var uniqueFileName = $"{Guid.NewGuid()}_{Path.GetFileName(model.ReceiptFile.FileName)}";
            var filePath = Path.Combine(uploadsFolder, uniqueFileName);

            using (var fileStream = new FileStream(filePath, FileMode.Create))
            {
                await model.ReceiptFile.CopyToAsync(fileStream);
            }
            receiptUrl = $"/uploads/receipts/{uniqueFileName}";
        }

        var expense = new Expense
        {
            ProjectId = model.ProjectId,
            Amount = model.Amount,
            Currency = model.Currency,
            Description = model.Description,
            DocumentType = model.DocumentType, // Map DocumentType vào Database
            ReceiptUrl = receiptUrl ?? "",
            Status = model.Status,
            CreatedDate = DateTime.UtcNow
        };

        _ctx.Expenses.Add(expense);
        return await _ctx.SaveChangesAsync() > 0;
    }

    public async Task<ExpenseItemViewModel?> GetExpenseDetailsAsync(int? id)
    {
        if (id == null) return null;

        var expense = await _ctx.Expenses
            .Include(e => e.Project)
            .FirstOrDefaultAsync(e => e.Id == id);

        if (expense == null) return null;

        return new ExpenseItemViewModel
        {
            Id = expense.Id,
            ProjectId = expense.ProjectId,
            ProjectName = expense.Project?.Name ?? "N/A",
            Amount = expense.Amount,
            Currency = expense.Currency,
            Description = expense.Description ?? string.Empty,
            Status = expense.Status,
            StatusLabel = expense.Status switch
            {
                ExpenseStatus.Pending => "Đang chờ",
                ExpenseStatus.NeedsMore => "Cần bổ sung",
                ExpenseStatus.Recorded => "Đã ghi",
                ExpenseStatus.Rejected => "Bị từ chối",
                _ => "Không xác định"
            },
            StatusColor = expense.Status switch
            {
                ExpenseStatus.Pending => "bg-orange-100 text-orange-800",
                ExpenseStatus.NeedsMore => "bg-orange-100 text-orange-800",
                ExpenseStatus.Recorded => "bg-green-100 text-green-800",
                ExpenseStatus.Rejected => "bg-red-100 text-red-800",
                _ => "bg-gray-100 text-gray-800"
            },
            CreatedDate = expense.CreatedDate,
            CreatedDateFormatted = expense.CreatedDate.ToString("dd/MM/yyyy")
        };
    }

    public async Task<(ExpenseEditViewModel vm, List<object> projects)?> GetExpenseForEditAsync(int? id)
    {
        if (id == null) return null;

        var expense = await _ctx.Expenses.FirstOrDefaultAsync(e => e.Id == id);
        if (expense == null) return null;

        var projects = await _ctx.Projects
            .Select(p => new { p.Id, p.Name })
            .ToListAsync<object>();

        var vm = new ExpenseEditViewModel
        {
            Id = expense.Id,
            ProjectId = expense.ProjectId,
            Amount = expense.Amount,
            Currency = expense.Currency,
            Description = expense.Description ?? string.Empty,
            Status = expense.Status,
            ProjectName = (await _ctx.Projects.FirstOrDefaultAsync(p => p.Id == expense.ProjectId))?.Name ?? string.Empty
        };

        return (vm, projects);
    }

    public async Task<bool> UpdateExpenseAsync(int id, ExpenseEditViewModel model)
    {
        var expense = await _ctx.Expenses.FirstOrDefaultAsync(e => e.Id == id);
        if (expense == null) return false;

        expense.ProjectId = model.ProjectId;
        expense.Amount = model.Amount;
        expense.Currency = model.Currency;
        expense.Description = model.Description;
        expense.Status = model.Status;

        await _ctx.SaveChangesAsync();

        return true;
    }

    public async Task<bool> DeleteExpenseAsync(int id)
    {
        var expense = await _ctx.Expenses.FirstOrDefaultAsync(e => e.Id == id);
        if (expense == null) return false;

        _ctx.Expenses.Remove(expense);
        await _ctx.SaveChangesAsync();

        return true;
    }

    public async Task<ExpenseReviewViewModel?> GetExpenseForReviewAsync(int? id)
    {
        if (id == null) return null;

        var expense = await _ctx.Expenses
            .Include(e => e.Project)
            .FirstOrDefaultAsync(e => e.Id == id);

        if (expense == null) return null;

        return new ExpenseReviewViewModel
        {
            Id = expense.Id,
            ProjectName = expense.Project?.Name ?? "N/A",
            Amount = expense.Amount,
            Currency = expense.Currency,
            Description = expense.Description ?? string.Empty,
            Status = expense.Status,
            StatusLabel = expense.Status switch
            {
                ExpenseStatus.Pending => "Đang chờ",
                ExpenseStatus.NeedsMore => "Cần bổ sung",
                ExpenseStatus.Recorded => "Đã ghi",
                ExpenseStatus.Rejected => "Bị từ chối",
                _ => "Không xác định"
            },
            CreatedDateFormatted = expense.CreatedDate.ToString("dd/MM/yyyy"),
            NewStatus = expense.Status
        };
    }

    public async Task<bool> UpdateExpenseStatusAsync(int id, ExpenseReviewViewModel model)
    {
        var expense = await _ctx.Expenses.FirstOrDefaultAsync(e => e.Id == id);
        if (expense == null) return false;

        expense.Status = model.NewStatus;
        await _ctx.SaveChangesAsync();

        return true;
    }
}