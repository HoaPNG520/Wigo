using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using QuestPDF.Fluent;
using Wigo.Models.Enums;
using Wigo.Services;
using Wigo.ViewModels;

namespace Wigo.Controllers;

[Authorize]
public class ProjectsController : Controller
{
    private readonly IProjectService _projectService;

    public ProjectsController(IProjectService projectService)
    {
        _projectService = projectService;
    }

    [HttpGet]
    public async Task<IActionResult> Index()
    {
        var vm = await _projectService.GetProjectsAsync();
        return View(vm);
    }

    [HttpGet]
    public async Task<IActionResult> Details(int? id)
    {
        if (id == null) return NotFound();

        var vm = await _projectService.GetProjectDetailsAsync(id);
        if (vm == null) return NotFound();
        return View(vm);
    }

    [HttpGet]
    public async Task<IActionResult> Create()
    {
        return View(await _projectService.GetProjectForCreateAsync());
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(ProjectCreateViewModel model)
    {
        if (!ModelState.IsValid) return View(model);
        if (await _projectService.CreateProjectAsync(model)) return RedirectToAction(nameof(Index));
        return View(model);
    }

    [HttpGet]
    public async Task<IActionResult> Edit(int? id)
    {
        if (id == null) return NotFound();

        var vm = await _projectService.GetProjectForEditAsync(id);
        if (vm == null) return NotFound();
        return View(vm);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(int id, ProjectEditViewModel model)
    {
        if (id != model.Id) return NotFound();

        if (!ModelState.IsValid) return View(model);
        if (await _projectService.UpdateProjectAsync(id, model)) return RedirectToAction(nameof(Index));
        return View(model);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> UpdateStatus(int? id, ProjectStatus status)
    {
        if (id == null) return NotFound();
        if (await _projectService.UpdateProjectStatusAsync(id, status)) return RedirectToAction(nameof(Index));
        return NotFound();
    }
    [HttpGet]
    public async Task<IActionResult> Report(int? id)
    {
        if (id == null) return NotFound();

        var vm = await _projectService.GetProjectDetailsAsync(id);
        if (vm == null) return NotFound();

        return View(vm);
    }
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
    public async Task<IActionResult> ToggleArchive(int id)
    {
        var (success, message) = await _projectService.ToggleArchiveAsync(id);
        if (!success) return NotFound();

        TempData["SuccessMessage"] = message;
        return RedirectToAction(nameof(Index));
    }
}