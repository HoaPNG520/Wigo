using Microsoft.EntityFrameworkCore;
using OfficeOpenXml;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;
using Wigo.Data;
using Wigo.Models.Enums;

namespace Wigo.Services;

public class ReportExportService : IReportExportService
{
    private readonly WigoDbContext _context;

    public ReportExportService(WigoDbContext context)
    {
        _context = context;
    }

    public async Task<byte[]> GenerateExcelReportAsync(int? projectId, ExpenseStatus? status, string? type)
    {
        var query = _context.Expenses.AsNoTracking().AsQueryable();

        if (projectId.HasValue && projectId.Value > 0)
            query = query.Where(e => e.ProjectId == projectId.Value);
        if (status.HasValue)
            query = query.Where(e => e.Status == status.Value);
        if (type == "thu")
            query = query.Where(e => e.Amount > 0);
        else if (type == "chi")
            query = query.Where(e => e.Amount < 0);

        var items = await query.OrderByDescending(e => e.CreatedDate).ToListAsync();

        using var package = new ExcelPackage();
        var ws = package.Workbook.Worksheets.Add("SoThuChi_WIGO");

        string[] headers = ["Mã GD", "Ngày tạo", "Nội dung", "Loại", "Số tiền (VNĐ)", "Trạng thái"];
        for (int i = 0; i < headers.Length; i++)
        {
            ws.Cells[1, i + 1].Value = headers[i];
            ws.Cells[1, i + 1].Style.Font.Bold = true;
        }

        for (int r = 0; r < items.Count; r++)
        {
            var item = items[r];
            int row = r + 2;
            ws.Cells[row, 1].Value = $"UII-{item.Id:D4}";
            ws.Cells[row, 2].Value = item.CreatedDate.ToString("dd/MM/yyyy HH:mm");
            ws.Cells[row, 3].Value = item.Description;
            ws.Cells[row, 4].Value = item.Amount >= 0 ? "Thu" : "Chi";
            ws.Cells[row, 5].Value = item.Amount;
            ws.Cells[row, 5].Style.Numberformat.Format = "#,##0";
            ws.Cells[row, 6].Value = item.Status.ToString();
        }

        ws.Cells.AutoFitColumns();
        return await package.GetAsByteArrayAsync();
    }

    public async Task<byte[]> GeneratePdfReportAsync(int? projectId, bool onlyRecorded = false)
    {
        var project = projectId.HasValue
            ? await _context.Projects.AsNoTracking().FirstOrDefaultAsync(p => p.Id == projectId.Value)
            : await _context.Projects.AsNoTracking().FirstOrDefaultAsync();

        var query = _context.Expenses.AsNoTracking().AsQueryable();
        if (project != null)
            query = query.Where(e => e.ProjectId == project.Id);
        if (onlyRecorded)
            query = query.Where(e => e.Status == ExpenseStatus.Recorded);

        var items = await query.OrderByDescending(e => e.CreatedDate).ToListAsync();
        var totalIncome = items.Where(e => e.Amount > 0).Sum(e => e.Amount);
        var totalExpense = items.Where(e => e.Amount < 0).Sum(e => Math.Abs(e.Amount));
        var balance = totalIncome - totalExpense;

        var document = Document.Create(container =>
        {
            container.Page(page =>
            {
                page.Size(PageSizes.A4);
                page.Margin(32);
                page.DefaultTextStyle(x => x.FontSize(10));

                page.Header().Column(col =>
                {
                    col.Item().Text("BÁO CÁO MINH BẠCH TÀI CHÍNH — WIGO").Bold().FontSize(16).FontColor(Colors.Purple.Darken2);
                    col.Item().Text($"Dự án: {project?.Name ?? "Tất cả dự án"} | Ngày xuất: {DateTime.Now:dd/MM/yyyy HH:mm}").FontSize(9).FontColor(Colors.Grey.Darken1);
                });

                page.Content().PaddingVertical(16).Column(col =>
                {
                    col.Item().PaddingBottom(12).Row(row =>
                    {
                        row.RelativeItem().Border(1).BorderColor(Colors.Grey.Lighten2).Padding(8).Text($"Tổng thu: +{totalIncome:N0} ₫").Bold().FontColor(Colors.Green.Darken2);
                        row.RelativeItem().Border(1).BorderColor(Colors.Grey.Lighten2).Padding(8).Text($"Tổng chi: -{totalExpense:N0} ₫").Bold().FontColor(Colors.Red.Darken2);
                        row.RelativeItem().Border(1).BorderColor(Colors.Grey.Lighten2).Padding(8).Text($"Tồn quỹ: {balance:N0} ₫").Bold().FontColor(Colors.Purple.Darken2);
                    });

                    col.Item().Table(table =>
                    {
                        table.ColumnsDefinition(columns =>
                        {
                            columns.ConstantColumn(65);
                            columns.ConstantColumn(70);
                            columns.RelativeColumn();
                            columns.ConstantColumn(95);
                            columns.ConstantColumn(80);
                        });

                        table.Header(header =>
                        {
                            header.Cell().Background(Colors.Grey.Lighten3).Padding(5).Text("Mã GD").Bold();
                            header.Cell().Background(Colors.Grey.Lighten3).Padding(5).Text("Ngày").Bold();
                            header.Cell().Background(Colors.Grey.Lighten3).Padding(5).Text("Nội dung").Bold();
                            header.Cell().Background(Colors.Grey.Lighten3).Padding(5).AlignRight().Text("Số tiền").Bold();
                            header.Cell().Background(Colors.Grey.Lighten3).Padding(5).Text("Trạng thái").Bold();
                        });

                        foreach (var item in items)
                        {
                            table.Cell().BorderBottom(1).BorderColor(Colors.Grey.Lighten3).Padding(5).Text($"UII-{item.Id:D4}");
                            table.Cell().BorderBottom(1).BorderColor(Colors.Grey.Lighten3).Padding(5).Text(item.CreatedDate.ToString("dd/MM/yyyy"));
                            table.Cell().BorderBottom(1).BorderColor(Colors.Grey.Lighten3).Padding(5).Text(item.Description ?? "");
                            table.Cell().BorderBottom(1).BorderColor(Colors.Grey.Lighten3).Padding(5).AlignRight().Text($"{(item.Amount >= 0 ? "+" : "-")}{Math.Abs(item.Amount):N0} ₫");
                            table.Cell().BorderBottom(1).BorderColor(Colors.Grey.Lighten3).Padding(5).Text(item.Status.ToString());
                        }
                    });
                });

                page.Footer().AlignCenter().Text(x =>
                {
                    x.Span("Hệ thống Quản lý Tài trợ Cộng đồng WIGO — Trang ");
                    x.CurrentPageNumber();
                });
            });
        });

        return document.GeneratePdf();
    }
}