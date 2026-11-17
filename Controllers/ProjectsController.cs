using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using QuestPDF.Fluent;
using Wigo.Models.Enums;
using Wigo.Helpers;
using Wigo.Services;
using Wigo.ViewModels;

namespace Wigo.Controllers;

[Authorize]
public class ProjectsController : Controller
{
    private readonly IProjectService _projectService;
    private readonly IWigoUiService _ui;

    public ProjectsController(IProjectService projectService, IWigoUiService ui)
    {
        _projectService = projectService;
        _ui = ui;
    }

    // ---------------------------------------------------------------- tranbaoanh screens

    /// <summary>OrganizationDashboard</summary>
    [HttpGet]
    public async Task<IActionResult> Index() => View(await _ui.GetOrganizationAsync());

    /// <summary>ProjectOverview / EmptyProject</summary>
    [HttpGet]
    public async Task<IActionResult> Details(int? id) => await ProjectPage(id, "Details");

    /// <summary>BudgetView</summary>
    [HttpGet]
    public async Task<IActionResult> Budget(int? id) => await ProjectPage(id, "Budget");

    /// <summary>ReportView</summary>
    [HttpGet]
    public async Task<IActionResult> Report(int? id) => await ProjectPage(id, "Report");

    /// <summary>ShareView</summary>
    [HttpGet]
    public async Task<IActionResult> Share(int? id) => await ProjectPage(id, "Share");

    private async Task<IActionResult> ProjectPage(int? id, string view)
    {
        id ??= Request.ActiveProjectId() ?? await _ui.DefaultProjectIdAsync();
        if (id == null) return RedirectToAction(nameof(Index));
        var vm = await _ui.GetProjectPageAsync(id.Value);
        if (vm == null) return NotFound();
        this.RememberProject(vm.Project.Id);
        return View(view, vm);
    }

    /// <summary>Full-page fallback for CreateProjectDialog.</summary>
    [HttpGet]
    public IActionResult Create() => View(new WigoCreateProjectInput
    {
        Name = "Tết sẻ chia 2027",
        Budget = 30_000_000,
        StartDate = new DateTime(2027, 1, 5),
        EndDate = new DateTime(2027, 2, 15),
    });

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(WigoCreateProjectInput model)
    {
        if (string.IsNullOrWhiteSpace(model.Name) || model.StartDate == null || model.EndDate == null || model.EndDate < model.StartDate)
        {
            ModelState.AddModelError(string.Empty, "Vui lòng nhập tên dự án và thời gian hợp lệ.");
            return View(model);
        }
        var id = await _ui.CreateProjectAsync(model, User.FindFirstValue(ClaimTypes.NameIdentifier));
        this.Toast("Đã tạo dự án nháp", "Thiết lập hạng mục ngân sách để bắt đầu nhận giao dịch.");
        return RedirectToAction(nameof(Details), new { id });
    }

    /// <summary>Full-page fallback for EditProjectDialog.</summary>
    [HttpGet]
    public async Task<IActionResult> Edit(int? id)
    {
        if (id == null) return NotFound();
        var project = await _ui.GetProjectAsync(id.Value);
        if (project == null) return NotFound();
        this.RememberProject(project.Id);
        return View(new WigoEditProjectInput { Id = project.Id, Name = project.Name, StartDate = project.StartDate?.ToString("dd/MM/yyyy"), EndDate = project.EndDate?.ToString("dd/MM/yyyy") });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(int id, WigoEditProjectInput model)
    {
        model.Id = id;
        if (!await _ui.UpdateProjectAsync(model)) return NotFound();
        this.Toast("Đã cập nhật dự án", "Thông tin dự án đã được lưu.");
        return RedirectToAction(nameof(Details), new { id });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Roles = "FinanceLead,Admin")]
    public async Task<IActionResult> Delete(int id)
    {
        if (!await _ui.DeleteProjectAsync(id)) return NotFound();
        Response.Cookies.Delete("wigo_project");
        this.Toast("Đã xóa dự án", "Dự án và giao dịch liên quan đã được xóa.", "neutral");
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> AddCategory(int id, string name, string total, string? color)
    {
        var amount = decimal.TryParse(new string((total ?? "").Where(char.IsDigit).ToArray()), out var t) ? t : 0;
        if (await _ui.AddCategoryAsync(id, name, amount, color)) this.Toast("Đã thêm hạng mục", name);
        else this.Toast("Chưa thêm được hạng mục", "Vui lòng nhập tên và ngân sách.", "warning");
        return RedirectToAction(nameof(Budget), new { id });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> AddFundingSource(int id, string name, string amount)
    {
        var value = decimal.TryParse(new string((amount ?? "").Where(char.IsDigit).ToArray()), out var a) ? a : 0;
        if (await _ui.AddFundingSourceAsync(id, name, value)) this.Toast("Đã thêm nguồn tài trợ", name);
        else this.Toast("Chưa thêm được nguồn tài trợ", "Vui lòng nhập tên và số tiền.", "warning");
        return RedirectToAction(nameof(Budget), new { id });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> SetPublic(int id, bool enabled)
    {
        if (!await _ui.SetPublicAsync(id, enabled)) return NotFound();
        if (IsAjax()) return Ok(new { enabled });
        this.Toast(enabled ? "Cổng minh bạch đã bật" : "Cổng minh bạch đã tắt", enabled ? "Đường dẫn công khai đang hoạt động." : "Đường dẫn công khai đã bị khóa.", enabled ? "success" : "warning");
        return RedirectToAction(nameof(Share), new { id });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> SetSubmissions(int id, bool open)
    {
        if (!await _ui.SetSubmissionsOpenAsync(id, open)) return NotFound();
        if (IsAjax()) return Ok(new { open });
        this.Toast(open ? "Đã mở nhận chứng từ" : "Đã dừng nhận chứng từ", open ? "Link và mã QR đang hoạt động." : "Link nộp chứng từ đã bị khóa.", open ? "success" : "warning");
        return RedirectToAction(nameof(Share), new { id });
    }

    private bool IsAjax() => Request.Headers["X-Requested-With"] == "fetch";

    [HttpGet]
    public async Task<IActionResult> ExportPdf(int id)
    {
        var project = await _projectService.GetProjectDetailsAsync(id);
        if (project == null) return NotFound();

        // Sử dụng QuestPDF để vẽ layout tĩnh
        QuestPDF.Settings.License = QuestPDF.Infrastructure.LicenseType.Community;

        var document = QuestPDF.Fluent.Document.Create(container =>
        {
            container.Page(page =>
            {
                page.Size(QuestPDF.Helpers.PageSizes.A4);
                page.Margin(2, QuestPDF.Infrastructure.Unit.Centimetre);
                page.DefaultTextStyle(x => x.FontSize(11));

                page.Header().Text($"Báo cáo tài chính: {project.Name}").SemiBold().FontSize(16);

                page.Content().PaddingVertical(1, QuestPDF.Infrastructure.Unit.Centimetre).Column(x =>
                {
                    x.Item().Text($"Tổng ngân sách: {project.Budget:N0} VNĐ");
                    x.Item().Text($"Tổng đã chi: {project.UsedBudget:N0} VNĐ");
                    x.Item().Text($"Số dư: {(project.Budget - project.UsedBudget):N0} VNĐ");
                });

                page.Footer().AlignCenter().Text(x =>
                {
                    x.Span("Trang ");
                    x.CurrentPageNumber();
                });
            });
        });

        var pdfBytes = document.GeneratePdf();
        return File(pdfBytes, "application/pdf", $"BaoCao_{project.Name}.pdf");
    }

    [HttpGet]
    public async Task<IActionResult> ExportExcel(int id)
    {
        var project = await _projectService.GetProjectDetailsAsync(id);
        if (project == null) return NotFound();


        using (var package = new OfficeOpenXml.ExcelPackage())
        {
            var worksheet = package.Workbook.Worksheets.Add("Giao Dịch");

            worksheet.Cells[1, 1].Value = "Ngày";
            worksheet.Cells[1, 2].Value = "Hạng mục";
            worksheet.Cells[1, 3].Value = "Số tiền";
            worksheet.Cells[1, 4].Value = "Trạng thái";

            var row = 2;
            foreach (var expense in project.Expenses)
            {
                worksheet.Cells[row, 1].Value = expense.CreatedDateFormatted;
                worksheet.Cells[row, 2].Value = expense.Description;
                worksheet.Cells[row, 3].Value = expense.Amount;
                worksheet.Cells[row, 4].Value = expense.StatusLabel;
                row++;
            }

            var stream = new MemoryStream();
            package.SaveAs(stream);
            stream.Position = 0;

            return File(stream, "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", $"GiaoDich_{project.Name}.xlsx");
        }
    }
    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Roles = "FinanceLead,Admin")]
    public async Task<IActionResult> ToggleArchive(int id, string? returnTo = null)
    {
        var (success, _) = await _projectService.ToggleArchiveAsync(id);
        if (!success) return NotFound();

        var project = await _ui.GetProjectAsync(id);
        if (project?.IsArchived == true)
            this.Toast("Đã đóng sổ và lưu trữ", "Dự án ngừng nhận giao dịch mới. Báo cáo và cổng công khai vẫn hoạt động.");
        else
            this.Toast("Đã mở lại dự án", "Dự án có thể nhận giao dịch mới.");
        return returnTo == "details" ? RedirectToAction(nameof(Details), new { id }) : RedirectToAction(nameof(Index));
    }
}