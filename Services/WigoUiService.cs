using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Wigo.Data;
using Wigo.Helpers;
using Wigo.Models;
using Wigo.Models.Enums;
using Wigo.ViewModels;

namespace Wigo.Services;

/// <summary>
/// Data for the screens ported from the tranbaoanh app. Totals follow lib/demo-selectors.ts:
///   spent    = recorded expenses (khoản chi)
///   received = funding sources + recorded income (khoản thu)
///   pending  = Pending + NeedsMore, recorded = Recorded
/// </summary>
public interface IWigoUiService
{
    Task<WigoOrganizationVm> GetOrganizationAsync();
    Task<WigoProjectPageVm?> GetProjectPageAsync(int projectId);
    Task<WigoProject?> GetProjectAsync(int projectId);
    Task<WigoExpensePageVm?> GetExpenseAsync(int expenseId);
    Task<WigoExpense?> GetExpenseByTokenAsync(string token);
    Task<int?> DefaultProjectIdAsync();
    Task<int> CreateProjectAsync(WigoCreateProjectInput input, string? userId);
    Task<bool> UpdateProjectAsync(WigoEditProjectInput input);
    Task<bool> DeleteProjectAsync(int projectId);
    Task<bool> SetPublicAsync(int projectId, bool enabled);
    Task<bool> SetSubmissionsOpenAsync(int projectId, bool open);
    Task<bool> AddCategoryAsync(int projectId, string name, decimal total, string? color);
    Task<bool> AddFundingSourceAsync(int projectId, string name, decimal amount);
    Task<WigoExpense?> DecideAsync(int expenseId, string decision, string? note);
    Task<(bool Success, string? Error, int ExpenseId)> SubmitAsync(WigoSubmitInput input, string? userId);
    Task<bool> ResubmitAsync(int expenseId, List<IFormFile>? files);
    Task<WigoMemberBillsVm> GetMemberBillsAsync(string? userId, string? memberName, int? projectId, IReadOnlyCollection<string>? tokens = null);
    Task<bool> CanResubmitAsync(int expenseId, string? userId, bool isLead, IReadOnlyCollection<string> tokens);
    Task<WigoPublicOrganizationVm> GetPublicOrganizationAsync(string? year, string? source);
}

public class WigoUiService : IWigoUiService
{
    private readonly WigoDbContext _ctx;
    private readonly IWebHostEnvironment _env;

    public WigoUiService(WigoDbContext ctx, IWebHostEnvironment env)
    {
        _ctx = ctx;
        _env = env;
    }

    // ------------------------------------------------------------------ helpers

    /// <summary>CreatedDate values are stored in UTC.</summary>
    public static DateTime ToLocal(DateTime utc) => WigoUi.ToLocal(utc);

    public static DateTime NowLocal() => WigoUi.NowLocal();

    private static string StatusKey(Project p) =>
        p.IsArchived || p.Status == ProjectStatus.Closed ? "archived" : p.Status == ProjectStatus.Preparing ? "preparing" : "active";

    private static List<WigoExpenseItem> ParseItems(string? json)
    {
        if (string.IsNullOrWhiteSpace(json)) return new();
        try
        {
            using var doc = JsonDocument.Parse(json);
            var list = new List<WigoExpenseItem>();
            foreach (var el in doc.RootElement.EnumerateArray())
            {
                var name = el.TryGetProperty("name", out var n) ? n.GetString() ?? "" : "";
                var qty = el.TryGetProperty("quantity", out var q) && q.TryGetInt32(out var qi) ? qi : 1;
                var price = el.TryGetProperty("unitPrice", out var u) && u.TryGetDecimal(out var ud) ? ud : 0;
                if (!string.IsNullOrWhiteSpace(name)) list.Add(new WigoExpenseItem(name, qty, price));
            }
            return list;
        }
        catch (JsonException) { return new(); }
    }

    private static List<string> EvidenceKinds(Expense e)
    {
        var kinds = (e.EvidenceKinds ?? "").Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).Distinct().ToList();
        if (kinds.Count == 0)
        {
            var url = (e.ReceiptUrl ?? "").ToLowerInvariant();
            kinds.Add(url.EndsWith(".pdf") ? "invoice_pdf" : (e.DocumentType ?? "").Contains("chuyển", StringComparison.OrdinalIgnoreCase) ? "transfer" : "invoice");
        }
        return kinds;
    }

    public static WigoExpense MapExpense(Expense e, string projectName)
    {
        var urls = (e.EvidenceUrls ?? "").Split('|', StringSplitOptions.RemoveEmptyEntries).ToList();
        if (urls.Count == 0 && !string.IsNullOrWhiteSpace(e.ReceiptUrl)) urls.Add(e.ReceiptUrl);
        var submitted = ToLocal(e.CreatedDate);
        return new WigoExpense
        {
            Id = e.Id,
            ProjectId = e.ProjectId,
            ProjectName = projectName,
            Title = string.IsNullOrWhiteSpace(e.Description) ? "Giao dịch" : e.Description!,
            Submitter = e.SubmitterName ?? e.CreatedByUser?.FullName ?? "Thành viên dự án",
            Payer = e.PayerName ?? e.SubmitterName ?? "—",
            Amount = Math.Abs(e.Amount),
            IsIncome = e.Amount > 0,
            TransactionDate = e.TransactionDate ?? submitted,
            SubmittedAt = submitted,
            Category = e.Category ?? (e.Amount > 0 ? "Khoản thu" : "Chưa phân hạng mục"),
            FundingSource = e.FundingSourceName ?? "—",
            Vendor = e.Vendor ?? "—",
            InvoiceNumber = e.InvoiceNumber ?? "—",
            Status = e.Status,
            Evidence = EvidenceKinds(e),
            EvidenceUrls = urls,
            Items = ParseItems(e.ItemsJson),
            Note = e.ReviewNote,
            Risk = string.IsNullOrWhiteSpace(e.Risk) ? "none" : e.Risk!,
        };
    }

    private static WigoProject MapProject(Project p)
    {
        var recorded = p.Expenses.Where(e => e.Status == ExpenseStatus.Recorded).ToList();
        var recordedCosts = recorded.Where(e => e.Amount < 0).ToList();
        var spent = recordedCosts.Sum(e => -e.Amount);
        var income = recorded.Where(e => e.Amount > 0).Sum(e => e.Amount);
        var funding = p.FundingSources.OrderBy(f => f.Id).Select(f => new WigoFundingSource
        {
            Id = f.Id,
            Name = f.Name,
            Amount = f.Amount,
            Spent = recordedCosts.Where(e => e.FundingSourceName == f.Name).Sum(e => -e.Amount)
        }).ToList();

        return new WigoProject
        {
            Id = p.Id,
            Name = p.Name,
            Organization = string.IsNullOrWhiteSpace(p.Organization) ? "Nhóm Nắng Ấm" : p.Organization,
            StartDate = p.StartDate,
            EndDate = p.EndDate,
            CreatedDate = ToLocal(p.CreatedDate),
            Budget = p.Budget,
            Received = funding.Sum(f => f.Amount) + income,
            Spent = spent,
            Status = StatusKey(p),
            RawStatus = p.Status,
            PublicEnabled = p.PublicEnabled,
            SubmissionsOpen = p.SubmissionsOpen && !p.IsArchived,
            PendingCount = p.Expenses.Count(e => e.Status == ExpenseStatus.Pending),
            NeedsMoreCount = p.Expenses.Count(e => e.Status == ExpenseStatus.NeedsMore),
            RecordedCount = recorded.Count,
            ArchivedAt = p.ArchivedAt,
            Location = p.Location,
            ImpactNote = p.ImpactNote,
            Impact = (p.ImpactItems ?? "").Split(';', StringSplitOptions.RemoveEmptyEntries)
                .Select(x => x.Split('|')).Where(x => x.Length == 3).Select(x => new WigoImpact(x[0], x[1], x[2])).ToList(),
            Categories = p.Categories.OrderBy(c => c.SortOrder).ThenBy(c => c.Id).Select(c => new WigoCategory
            {
                Id = c.Id,
                Name = c.Name,
                Total = c.Total,
                Color = c.Color,
                Spent = recordedCosts.Where(e => e.Category == c.Name).Sum(e => -e.Amount)
            }).ToList(),
            FundingSources = funding,
        };
    }

    private IQueryable<Project> ProjectsQuery() => _ctx.Projects
        .Include(p => p.Categories)
        .Include(p => p.FundingSources)
        .Include(p => p.Expenses)
        .AsSplitQuery()
        .AsNoTracking();

    // ------------------------------------------------------------------ queries

    public async Task<WigoOrganizationVm> GetOrganizationAsync()
    {
        var projects = await ProjectsQuery().OrderBy(p => p.Id).ToListAsync();
        var mapped = projects.Select(MapProject).ToList();
        var unresolved = projects.SelectMany(p => p.Expenses)
            .Where(e => e.Status == ExpenseStatus.Pending || e.Status == ExpenseStatus.NeedsMore)
            .OrderBy(e => e.CreatedDate).ToList();
        var allExpenses = projects.SelectMany(p => p.Expenses).Where(e => e.Status != ExpenseStatus.Rejected).ToList();
        var complete = allExpenses.Count(e => e.Status != ExpenseStatus.NeedsMore);

        return new WigoOrganizationVm
        {
            Projects = mapped,
            Received = mapped.Sum(p => p.Received),
            Spent = mapped.Sum(p => p.Spent),
            Pending = mapped.Sum(p => p.UnresolvedCount),
            Recorded = mapped.Sum(p => p.RecordedCount),
            NeedsMore = mapped.Sum(p => p.NeedsMoreCount),
            FundingSourceCount = mapped.SelectMany(p => p.FundingSources).Select(f => f.Name).Distinct().Count(),
            ProjectsWithPending = mapped.Count(p => p.UnresolvedCount > 0),
            OldestPendingDays = unresolved.Count == 0 ? 0 : Math.Max(0, (int)(DateTime.UtcNow - unresolved[0].CreatedDate).TotalDays),
            FirstUnresolvedExpenseId = unresolved.FirstOrDefault()?.Id,
            EvidenceCompletePercent = allExpenses.Count == 0 ? 100 : (int)Math.Round(complete * 100.0 / allExpenses.Count),
            UpdatedAt = NowLocal(),
        };
    }

    public async Task<WigoProject?> GetProjectAsync(int projectId)
    {
        var p = await ProjectsQuery().FirstOrDefaultAsync(x => x.Id == projectId);
        return p == null ? null : MapProject(p);
    }

    public async Task<WigoProjectPageVm?> GetProjectPageAsync(int projectId)
    {
        var p = await ProjectsQuery().FirstOrDefaultAsync(x => x.Id == projectId);
        if (p == null) return null;
        var users = await _ctx.Users.AsNoTracking().ToDictionaryAsync(u => u.Id, u => u.FullName);
        var expenses = p.Expenses.OrderByDescending(e => e.CreatedDate).Select(e =>
        {
            var row = MapExpense(e, p.Name);
            if (e.SubmitterName == null && e.CreatedByUserId != null && users.TryGetValue(e.CreatedByUserId, out var fullName) && !string.IsNullOrWhiteSpace(fullName))
                row.Submitter = fullName!;
            return row;
        }).ToList();
        return new WigoProjectPageVm { Project = MapProject(p), Expenses = expenses, UpdatedAt = NowLocal() };
    }

    public async Task<WigoExpensePageVm?> GetExpenseAsync(int expenseId)
    {
        var e = await _ctx.Expenses.Include(x => x.CreatedByUser).AsNoTracking().FirstOrDefaultAsync(x => x.Id == expenseId);
        if (e == null) return null;
        var project = await GetProjectAsync(e.ProjectId);
        if (project == null) return null;
        var row = MapExpense(e, project.Name);
        row.TrackingToken = await _ctx.TrackingTokens.Where(t => t.ExpenseId == e.Id).OrderByDescending(t => t.Id).Select(t => t.Token).FirstOrDefaultAsync();
        return new WigoExpensePageVm { Project = project, Expense = row };
    }

    public async Task<WigoExpense?> GetExpenseByTokenAsync(string token)
    {
        var t = await _ctx.TrackingTokens.AsNoTracking().FirstOrDefaultAsync(x => x.Token == token);
        if (t?.ExpenseId == null) return null;
        return (await GetExpenseAsync(t.ExpenseId.Value))?.Expense;
    }

    public async Task<int?> DefaultProjectIdAsync() =>
        await _ctx.Projects.Where(p => !p.IsArchived && p.Status == ProjectStatus.Active).OrderBy(p => p.Id).Select(p => (int?)p.Id).FirstOrDefaultAsync()
        ?? await _ctx.Projects.OrderBy(p => p.Id).Select(p => (int?)p.Id).FirstOrDefaultAsync();

    // ------------------------------------------------------------------ project commands

    public async Task<int> CreateProjectAsync(WigoCreateProjectInput input, string? userId)
    {
        var project = new Project
        {
            Name = string.IsNullOrWhiteSpace(input.Name) ? "Dự án chưa đặt tên" : input.Name.Trim(),
            Budget = Math.Max(0, input.Budget),
            StartDate = input.StartDate,
            EndDate = input.EndDate,
            Status = ProjectStatus.Preparing,
            PublicEnabled = false,
            SubmissionsOpen = false,
            CreatedDate = DateTime.UtcNow,
            CreatedByUserId = userId,
        };
        _ctx.Projects.Add(project);
        await _ctx.SaveChangesAsync();
        return project.Id;
    }

    private static DateTime? ParseDate(string? value)
    {
        if (string.IsNullOrWhiteSpace(value)) return null;
        var formats = new[] { "dd/MM/yyyy", "d/M/yyyy", "yyyy-MM-dd" };
        return DateTime.TryParseExact(value.Trim(), formats, System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.None, out var d) ? d : null;
    }

    public async Task<bool> UpdateProjectAsync(WigoEditProjectInput input)
    {
        var p = await _ctx.Projects.FindAsync(input.Id);
        if (p == null) return false;
        if (!string.IsNullOrWhiteSpace(input.Name)) p.Name = input.Name.Trim();
        p.StartDate = ParseDate(input.StartDate) ?? p.StartDate;
        p.EndDate = ParseDate(input.EndDate) ?? p.EndDate;
        return await _ctx.SaveChangesAsync() >= 0;
    }

    public async Task<bool> DeleteProjectAsync(int projectId)
    {
        var p = await _ctx.Projects.FindAsync(projectId);
        if (p == null) return false;
        var tokens = await _ctx.TrackingTokens.Where(t => t.Expense != null && t.Expense.ProjectId == projectId).ToListAsync();
        _ctx.TrackingTokens.RemoveRange(tokens);
        _ctx.Projects.Remove(p); // categories, funding sources and expenses cascade
        return await _ctx.SaveChangesAsync() > 0;
    }

    public async Task<bool> SetPublicAsync(int projectId, bool enabled)
    {
        var p = await _ctx.Projects.FindAsync(projectId);
        if (p == null) return false;
        p.PublicEnabled = enabled;
        await _ctx.SaveChangesAsync();
        return true;
    }

    public async Task<bool> SetSubmissionsOpenAsync(int projectId, bool open)
    {
        var p = await _ctx.Projects.FindAsync(projectId);
        if (p == null) return false;
        p.SubmissionsOpen = open;
        await _ctx.SaveChangesAsync();
        return true;
    }

    public async Task<bool> AddCategoryAsync(int projectId, string name, decimal total, string? color)
    {
        if (string.IsNullOrWhiteSpace(name) || !await _ctx.Projects.AnyAsync(p => p.Id == projectId)) return false;
        var order = await _ctx.BudgetCategories.Where(c => c.ProjectId == projectId).CountAsync();
        var palette = new[] { "#5f31a8", "#f49e1b", "#8f6bc5", "#2f7d68", "#f18a73", "#315f92" };
        _ctx.BudgetCategories.Add(new BudgetCategory
        {
            ProjectId = projectId,
            Name = name.Trim(),
            Total = Math.Max(0, total),
            Color = string.IsNullOrWhiteSpace(color) ? palette[order % palette.Length] : color!,
            SortOrder = order,
        });
        await _ctx.SaveChangesAsync();
        return true;
    }

    public async Task<bool> AddFundingSourceAsync(int projectId, string name, decimal amount)
    {
        if (string.IsNullOrWhiteSpace(name) || !await _ctx.Projects.AnyAsync(p => p.Id == projectId)) return false;
        _ctx.FundingSources.Add(new FundingSource { ProjectId = projectId, Name = name.Trim(), Amount = Math.Max(0, amount) });
        await _ctx.SaveChangesAsync();
        return true;
    }

    // ------------------------------------------------------------------ expense commands

    public async Task<WigoExpense?> DecideAsync(int expenseId, string decision, string? note)
    {
        var e = await _ctx.Expenses.Include(x => x.Project).FirstOrDefaultAsync(x => x.Id == expenseId);
        if (e == null) return null;
        var label = e.Amount > 0 ? "khoản thu" : "khoản chi";
        switch (decision)
        {
            case "approve":
                e.Status = ExpenseStatus.Recorded;
                e.ReviewNote = string.IsNullOrWhiteSpace(note) ? $"Người phụ trách đã kiểm tra và chấp nhận {label}." : note.Trim();
                break;
            case "more":
                e.Status = ExpenseStatus.NeedsMore;
                e.ReviewNote = string.IsNullOrWhiteSpace(note) ? "Vui lòng bổ sung ảnh rõ hơn để người phụ trách kiểm tra." : note.Trim();
                break;
            case "reject":
                e.Status = ExpenseStatus.Rejected;
                e.ReviewNote = string.IsNullOrWhiteSpace(note) ? "Giao dịch không thuộc phạm vi dự án." : note.Trim();
                break;
            default:
                return null;
        }
        await _ctx.SaveChangesAsync();
        return MapExpense(e, e.Project?.Name ?? "");
    }

    private async Task<(List<string> Urls, string? Error)> SaveFilesAsync(IEnumerable<IFormFile> files)
    {
        var folder = Path.Combine(_env.WebRootPath, "uploads", "receipts");
        Directory.CreateDirectory(folder);
        var urls = new List<string>();
        foreach (var file in files.Where(f => f.Length > 0))
        {
            await using var read = file.OpenReadStream();
            var hash = Convert.ToHexString(await SHA256.HashDataAsync(read)).ToLowerInvariant();
            if (Directory.GetFiles(folder, $"{hash}_*").Length > 0)
                return (urls, $"Chứng từ '{file.FileName}' trùng hoàn toàn với file đã nộp trước đó.");
            var stored = $"{hash}_{Path.GetFileName(file.FileName)}";
            read.Position = 0;
            await using var write = new FileStream(Path.Combine(folder, stored), FileMode.Create);
            await read.CopyToAsync(write);
            urls.Add($"/uploads/receipts/{stored}");
        }
        return (urls, null);
    }

    private static decimal ParseMoney(string? value)
    {
        var digits = new string((value ?? "").Where(char.IsDigit).ToArray());
        return decimal.TryParse(digits, out var d) ? d : 0;
    }

    public async Task<(bool Success, string? Error, int ExpenseId)> SubmitAsync(WigoSubmitInput input, string? userId)
    {
        var project = await _ctx.Projects.AsNoTracking().FirstOrDefaultAsync(p => p.Id == input.ProjectId);
        if (project == null) return (false, "Dự án không tồn tại.", 0);
        if (project.IsArchived || !project.SubmissionsOpen) return (false, "Dự án đã dừng nhận chứng từ.", 0);

        var transfer = input.TransferFiles ?? new();
        var invoice = input.InvoiceFiles ?? new();
        if (transfer.Count + invoice.Count == 0) return (false, "Bạn cần tải ít nhất một chứng từ để tiếp tục.", 0);

        var (urls, error) = await SaveFilesAsync(transfer.Concat(invoice));
        if (error != null) return (false, error, 0);

        var isIncome = input.TransactionType.Equals("thu", StringComparison.OrdinalIgnoreCase);
        var amount = ParseMoney(input.Amount);
        if (amount <= 0) return (false, "Vui lòng nhập tổng tiền.", 0);

        var kinds = new List<string>();
        if (transfer.Count > 0) kinds.Add("transfer");
        if (invoice.Count > 0) kinds.Add(invoice.All(f => f.FileName.EndsWith(".pdf", StringComparison.OrdinalIgnoreCase)) ? "invoice_pdf" : "invoice");

        var txDate = ParseDate(input.TransactionDate) ?? NowLocal().Date;
        if (TimeSpan.TryParse(input.TransactionTime, out var time)) txDate = txDate.Date + time;

        var expense = new Expense
        {
            ProjectId = project.Id,
            Amount = isIncome ? amount : -amount,
            Currency = "VNĐ",
            Description = string.IsNullOrWhiteSpace(input.Purpose) ? (isIncome ? "Khoản thu" : "Khoản chi") : input.Purpose.Trim(),
            SubmitterName = input.SubmitterName?.Trim(),
            PayerName = input.PayerName?.Trim(),
            Activity = input.Activity,
            Vendor = input.Vendor?.Trim(),
            InvoiceNumber = input.InvoiceNumber?.Trim(),
            Category = input.Category?.Trim(),
            FundingSourceName = input.FundingSource?.Trim(),
            ItemsJson = input.ItemsJson,
            TransactionDate = txDate,
            EvidenceKinds = string.Join(',', kinds),
            EvidenceUrls = string.Join('|', urls),
            ReceiptUrl = urls.FirstOrDefault() ?? "",
            DocumentType = isIncome ? "Phiếu thu" : "Hóa đơn / Chứng từ",
            Risk = "none",
            Status = ExpenseStatus.Pending,
            CreatedDate = DateTime.UtcNow,
            CreatedByUserId = userId,
        };
        _ctx.Expenses.Add(expense);
        await _ctx.SaveChangesAsync();

        _ctx.TrackingTokens.Add(new TrackingToken
        {
            Token = "tk_" + Convert.ToHexString(RandomNumberGenerator.GetBytes(4)),
            ExpenseId = expense.Id,
            UserId = userId,
            ExpiresAt = DateTime.UtcNow.AddYears(1),
        });
        await _ctx.SaveChangesAsync();
        return (true, null, expense.Id);
    }

    public async Task<bool> ResubmitAsync(int expenseId, List<IFormFile>? files)
    {
        var e = await _ctx.Expenses.FirstOrDefaultAsync(x => x.Id == expenseId);
        if (e == null || files == null || files.Count == 0) return false;
        var (urls, error) = await SaveFilesAsync(files);
        if (error != null || urls.Count == 0) return false;
        e.EvidenceUrls = string.Join('|', new[] { e.EvidenceUrls }.Where(s => !string.IsNullOrEmpty(s)).Concat(urls));
        if (string.IsNullOrEmpty(e.ReceiptUrl)) e.ReceiptUrl = urls[0];
        e.Status = ExpenseStatus.Pending;
        await _ctx.SaveChangesAsync();
        return true;
    }

    public async Task<bool> CanResubmitAsync(int expenseId, string? userId, bool isLead, IReadOnlyCollection<string> tokens)
    {
        if (isLead) return true;
        var tokenList = tokens.ToList();
        return await _ctx.Expenses.AnyAsync(e => e.Id == expenseId && userId != null && e.CreatedByUserId == userId)
            || await _ctx.TrackingTokens.AnyAsync(t => t.ExpenseId == expenseId && tokenList.Contains(t.Token));
    }

    public async Task<WigoMemberBillsVm> GetMemberBillsAsync(string? userId, string? memberName, int? projectId, IReadOnlyCollection<string>? tokens = null)
    {
        var tokenList = (tokens ?? Array.Empty<string>()).ToList();
        var trackedIds = _ctx.TrackingTokens.Where(t => t.ExpenseId != null && tokenList.Contains(t.Token)).Select(t => t.ExpenseId!.Value);
        var mine = _ctx.Expenses.Where(e => (userId != null && e.CreatedByUserId == userId) || trackedIds.Contains(e.Id));
        var pid = projectId ?? await mine
            .OrderByDescending(e => e.CreatedDate).Select(e => (int?)e.ProjectId).FirstOrDefaultAsync()
            ?? await DefaultProjectIdAsync() ?? 0;
        var page = await GetProjectPageAsync(pid);
        var vm = new WigoMemberBillsVm { MemberName = memberName ?? "Thành viên dự án" };
        if (page == null) return vm;
        var mineIds = (await mine.Select(e => e.Id).ToListAsync()).ToHashSet();
        vm.Project = page.Project;
        vm.Expenses = page.Expenses.Where(e => mineIds.Contains(e.Id) || (!string.IsNullOrEmpty(memberName) && e.Submitter == memberName)).ToList();
        return vm;
    }

    public async Task<WigoPublicOrganizationVm> GetPublicOrganizationAsync(string? year, string? source)
    {
        var projects = (await ProjectsQuery().Where(p => p.PublicEnabled).OrderBy(p => p.Id).ToListAsync()).Select(MapProject).ToList();
        string YearOf(WigoProject p) => (p.EndDate ?? p.CreatedDate).Year.ToString();
        var vm = new WigoPublicOrganizationVm
        {
            Year = string.IsNullOrWhiteSpace(year) ? "all" : year,
            Source = string.IsNullOrWhiteSpace(source) ? "all" : source,
            Years = projects.Select(YearOf).Distinct().OrderByDescending(y => y).ToList(),
            Sources = projects.SelectMany(p => p.FundingSources.Select(f => f.Name)).Distinct().ToList(),
            Streak = projects.Count,
        };
        vm.Projects = projects.Where(p => (vm.Year == "all" || YearOf(p) == vm.Year) && (vm.Source == "all" || p.FundingSources.Any(f => f.Name == vm.Source))).ToList();
        vm.Received = vm.Projects.Sum(vm.ReceivedFor);
        vm.Spent = vm.Projects.Sum(vm.SpentFor);
        return vm;
    }
}
